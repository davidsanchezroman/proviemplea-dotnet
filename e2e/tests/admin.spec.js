// Panel OMIL: revisión y rechazo de un vecino con motivo (RF_06).
// Crea un vecino nuevo con correo @e2e.invalid para no tocar los datos de demo
// (María Contreras debe seguir Pendiente para la demo en vivo).
import { test, expect } from '@playwright/test';
import { API, PDF_MINIMO, runValido, sesion } from '../soporte.js';

test.use({ storageState: sesion('admin') });

async function registrarVecinoPrueba() {
  const comunas = await fetch(`${API}/comunas`).then((r) => r.json());
  const providencia = comunas.find((c) => /providencia/i.test(c.nombre));
  const sufijo = Date.now().toString().slice(-7);
  const form = new FormData();
  form.append('Run', runValido(`3${sufijo}`));
  form.append('NombreCompleto', 'Vecino Prueba E2E');
  form.append('Email', `vecino.${sufijo}@e2e.invalid`);
  form.append('Password', 'ClaveE2E2026!');
  form.append('ComunaId', String(providencia.id));
  form.append('Comprobante', new Blob([PDF_MINIMO], { type: 'application/pdf' }), 'comprobante.pdf');
  const r = await fetch(`${API}/vecinos/registro`, { method: 'POST', body: form });
  if (r.status !== 201) throw new Error(`Registro de vecino E2E falló: HTTP ${r.status} ${await r.text()}`);
  return r.json();
}

test.describe('Panel OMIL', () => {
  test('E2E-15 el panel lista los vecinos pendientes', async ({ page }) => {
    const respuesta = page.waitForResponse((r) => r.url().includes('/api/admin/vecinos') && r.status() === 200);
    await page.goto('/admin/talentos');
    const datos = await (await respuesta).json();
    expect(datos.totalResultados).toBeGreaterThan(0);
    await expect(page.getByText(datos.resultados[0].email).first()).toBeVisible();
  });

  test('E2E-16 rechazar exige un motivo de 10 caracteres y queda registrado', async ({ page }) => {
    const vecino = await registrarVecinoPrueba();
    const { id } = vecino;

    await page.goto(`/admin/talentos/${id}`);
    await expect(page.getByText('Vecino Prueba E2E').first()).toBeVisible();
    // El comprobante subido aparece para revisión.
    await expect(page.getByText('comprobante.pdf')).toBeVisible();

    const motivo = page.getByPlaceholder('Motivo obligatorio al rechazar (mínimo 10 caracteres)');
    await motivo.fill('corto');
    await page.getByRole('button', { name: 'Rechazar' }).click();
    await expect(page.getByText('Debe indicar un motivo de al menos 10 caracteres.')).toBeVisible();

    const patch = page.waitForResponse((r) => r.url().includes(`/api/admin/vecinos/${id}/estado`));
    await motivo.fill('El comprobante no es legible (prueba E2E).');
    await page.getByRole('button', { name: 'Rechazar' }).click();
    expect((await patch).status()).toBe(200);

    const token = await page.evaluate(() => localStorage.getItem('token'));
    const detalle = await fetch(`${API}/admin/vecinos/${id}`, {
      headers: { Authorization: `Bearer ${token}` },
    }).then((r) => r.json());
    expect(detalle.vecino.estadoValidacion).toBe('Rechazada');
    expect(detalle.historial.length).toBeGreaterThan(0);
    // La ficha muestra el historial con el motivo (antes solo estaba en la API).
    await expect(page.getByText('Motivo: El comprobante no es legible (prueba E2E).')).toBeVisible();
  });

  test('E2E-24 "Rechazar" desde el listado lleva a la ficha para indicar el motivo', async ({ page }) => {
    const { id } = await registrarVecinoPrueba();
    await page.goto('/admin/talentos');
    const fila = page.locator('tr', { hasText: `ID: ${id}` });
    await fila.getByRole('link', { name: 'Rechazar' }).click();
    await expect(page).toHaveURL(new RegExp(`/admin/talentos/${id}$`));

    // Limpieza: se rechaza con motivo para que el vecino de prueba no quede pendiente en la demo.
    await page.getByPlaceholder('Motivo obligatorio al rechazar (mínimo 10 caracteres)')
      .fill('Vecino de prueba E2E, se rechaza al terminar.');
    const patch = page.waitForResponse((r) => r.url().includes(`/api/admin/vecinos/${id}/estado`));
    await page.getByRole('button', { name: 'Rechazar' }).click();
    expect((await patch).status()).toBe(200);
  });

  test('E2E-26 el comprobante de los datos demo es un PDF legible rotulado como ficticio', async ({ page }) => {
    // Solo lectura: María Contreras debe seguir Pendiente para la demo.
    await page.goto('/admin/talentos');
    const token = await page.evaluate(() => localStorage.getItem('token'));
    const auth = { headers: { Authorization: `Bearer ${token}` } };
    const pendientes = await fetch(`${API}/admin/vecinos?estado=Pendiente`, auth).then((r) => r.json());
    const maria = pendientes.resultados.find((v) => v.email === 'maria.contreras@demo.cl');
    expect(maria, 'María Contreras debe seguir Pendiente').toBeTruthy();
    const detalle = await fetch(`${API}/admin/vecinos/${maria.id}`, auth).then((r) => r.json());
    const archivo = await fetch(`${API}/admin/comprobantes/${detalle.comprobantes[0].id}/archivo`, auth);
    expect(archivo.headers.get('content-type')).toContain('application/pdf');
    const texto = Buffer.from(await archivo.arrayBuffer()).toString('latin1');
    expect(texto.startsWith('%PDF-')).toBe(true);
    expect(texto).toContain('DOCUMENTO FICTICIO');
  });
});
