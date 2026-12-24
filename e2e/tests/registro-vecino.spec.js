// Registro de vecinos por el formulario real (PB_08, RF_01): validación del comprobante en la
// API, cuenta Pendiente y comprobante que la OMIL recupera sin alteraciones. El vecino creado
// usa un correo @e2e.invalid y se rechaza al terminar. Prefijo de RUN reservado: 7.
// E2E-51: rechazado, sube un comprobante nuevo desde el login y vuelve a Pendiente.
// E2E-82 (dentro de E2E-37): un 400 de validación muestra el motivo de la API, no el título genérico.
import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
import { fileURLToPath } from 'node:url';
import { test, expect } from '@playwright/test';
import { API, api, runValido, tokenDe } from '../soporte.js';

const aqui = path.dirname(fileURLToPath(import.meta.url));
const PDF_DEMO = path.join(aqui, '..', '..', 'demo', 'comprobante-demo.pdf');
const MOTIVO_LIMPIEZA = 'Vecino de prueba E2E, se rechaza al terminar.';
const sha256 = (bytes) => crypto.createHash('sha256').update(bytes).digest('hex');

test.describe.serial('Registro de vecino (formulario)', () => {
  const sufijo = Date.now().toString().slice(-7);
  const email = `registro.${sufijo}@e2e.invalid`;
  let vecinoId;

  test.afterAll(async () => {
    // Si E2E-37 falló a medias, el vecino se busca por correo entre los pendientes.
    const admin = tokenDe('admin');
    if (!vecinoId) {
      const pendientes = await api(admin, 'GET', '/admin/vecinos?estado=Pendiente&tamanoPagina=50');
      vecinoId = pendientes.body?.resultados?.find((v) => v.email === email)?.id;
    }
    if (vecinoId) {
      const r = await api(admin, 'PATCH', `/admin/vecinos/${vecinoId}/estado`, { estado: 'Rechazada', motivo: MOTIVO_LIMPIEZA });
      if (r.status !== 200) console.warn(`Limpieza E2E: no se pudo rechazar al vecino ${vecinoId} (HTTP ${r.status})`);
    }
  });

  test('E2E-37 el formulario rechaza un archivo disfrazado y registra al vecino como Pendiente', async ({ page }) => {
    // El id se toma apenas la API responde 201, para que la limpieza funcione aunque algo falle después.
    page.on('response', async (r) => {
      if (r.url().endsWith('/api/vecinos/registro') && r.status() === 201) vecinoId ??= (await r.json()).id;
    });
    await page.goto('/registro/talento');
    await page.locator('input[name="run"]').fill(runValido(`7${sufijo}`));
    await page.locator('input[name="nombreCompleto"]').fill('Vecina Registro Formulario');
    await page.locator('input[name="email"]').fill(email);
    await page.locator('select[name="comunaId"]').selectOption({ label: 'Providencia' });
    await page.locator('input[name="password"]').fill('ClaveE2E2026!');
    await page.locator('input[name="confirmarPassword"]').fill('ClaveE2E2026!');
    // El consentimiento aparece cuando carga la política de privacidad.
    await page.getByRole('checkbox', { name: /Acepto expresamente el tratamiento/ }).check();
    const archivo = page.locator('input[type="file"]');

    // Texto con extensión .pdf: la API revisa la firma del archivo, no la extensión.
    await archivo.setInputFiles({ name: 'boleta.pdf', mimeType: 'application/pdf', buffer: Buffer.from('no soy un pdf') });
    const rechazo = page.waitForResponse((r) => r.url().endsWith('/api/vecinos/registro'));
    await page.getByRole('button', { name: 'Crear cuenta vecino' }).click();
    expect((await rechazo).status()).toBe(400);
    // Mensaje de error de la API (el aviso de la política usa role="alert"; este no).
    const aviso = page.locator('div.bg-red-50:not([role="alert"])');
    await expect(aviso).toBeVisible();
    await expect(page.getByRole('heading', { name: 'Registro enviado' })).toHaveCount(0);

    // E2E-82: el aviso dice el motivo (errors de la API), no el título genérico en inglés.
    await page.locator('input[name="password"]').fill('corta');
    await page.locator('input[name="confirmarPassword"]').fill('corta');
    await archivo.setInputFiles(PDF_DEMO);
    const cortaRechazada = page.waitForResponse((r) => r.url().endsWith('/api/vecinos/registro'));
    await page.getByRole('button', { name: 'Crear cuenta vecino' }).click();
    expect((await cortaRechazada).status()).toBe(400);
    await expect(aviso).toContainText('La contraseña debe tener entre 8 y 128 caracteres.');
    await expect(aviso).not.toContainText('validation errors');
    await page.locator('input[name="password"]').fill('ClaveE2E2026!');
    await page.locator('input[name="confirmarPassword"]').fill('ClaveE2E2026!');

    await archivo.setInputFiles(PDF_DEMO);
    const registro = page.waitForResponse((r) => r.url().endsWith('/api/vecinos/registro'));
    await page.getByRole('button', { name: 'Crear cuenta vecino' }).click();
    const respuesta = await registro;
    expect(respuesta.status()).toBe(201);
    const cuerpo = await respuesta.json();
    vecinoId ??= cuerpo.id;
    expect(cuerpo.estadoValidacion).toBe('Pendiente');
    expect(JSON.stringify(cuerpo)).not.toMatch(/password|ClaveE2E/i);
    await expect(page.getByRole('heading', { name: 'Registro enviado' })).toBeVisible();
  });

  test('E2E-38 la OMIL descarga el comprobante idéntico al que subió el vecino', async () => {
    expect(vecinoId, 'E2E-38 depende del vecino creado en E2E-37').toBeDefined();
    const admin = tokenDe('admin');
    const detalle = await api(admin, 'GET', `/admin/vecinos/${vecinoId}`);
    expect(detalle.status).toBe(200);
    expect(detalle.body.vecino.email).toBe(email);
    expect(detalle.body.vecino.estadoValidacion).toBe('Pendiente');
    const [comprobante] = detalle.body.comprobantes;
    expect(detalle.body.comprobantes).toHaveLength(1);   // el intento rechazado no dejó archivo
    expect(comprobante.nombreArchivoOriginal).toBe(path.basename(PDF_DEMO));

    const r = await fetch(`${API}/admin/comprobantes/${comprobante.id}/archivo`,
      { headers: { Authorization: `Bearer ${admin}` } });
    expect(r.status).toBe(200);
    expect(r.headers.get('content-type')).toContain('application/pdf');
    expect(r.headers.get('x-content-type-options')).toBe('nosniff');
    const bytes = Buffer.from(await r.arrayBuffer());
    expect(sha256(bytes)).toBe(sha256(fs.readFileSync(PDF_DEMO)));

    // Una empresa no puede ver comprobantes.
    const empresa = await fetch(`${API}/admin/comprobantes/${comprobante.id}/archivo`,
      { headers: { Authorization: `Bearer ${tokenDe('empresa')}` } });
    expect(empresa.status).toBe(403);
  });

  test('E2E-51 el vecino rechazado sube un comprobante nuevo desde el login', async ({ page }) => {
    expect(vecinoId, 'E2E-51 depende del vecino creado en E2E-37').toBeDefined();
    const admin = tokenDe('admin');
    const motivo = 'El comprobante no muestra el domicilio completo.';
    expect((await api(admin, 'PATCH', `/admin/vecinos/${vecinoId}/estado`, { estado: 'Rechazada', motivo })).status).toBe(200);

    await page.goto('/login');
    await page.getByLabel('Correo electrónico').fill(email);
    await page.getByLabel('Contraseña', { exact: true }).fill('ClaveE2E2026!');
    await page.getByRole('button', { name: /Iniciar sesión|Ingresar/ }).click();
    const aviso = page.getByRole('alert').filter({ hasText: motivo });
    await expect(aviso).toBeVisible();
    await aviso.getByRole('link', { name: 'Subir nuevo comprobante' }).click();

    await expect(page).toHaveURL(/\/comprobante$/);
    await expect(page.getByLabel('Correo electrónico')).toHaveValue(email);   // viene del login
    await page.getByLabel('Contraseña').fill('ClaveE2E2026!');
    await page.getByLabel(/Comprobante de residencia/).setInputFiles(PDF_DEMO);
    const envio = page.waitForResponse((r) => r.url().endsWith('/api/vecinos/comprobante'));
    await page.getByRole('button', { name: 'Enviar comprobante' }).click();
    expect((await envio).status()).toBe(200);
    await expect(page.getByRole('heading', { name: 'Comprobante recibido' })).toBeVisible();

    const detalle = await api(admin, 'GET', `/admin/vecinos/${vecinoId}`);
    expect(detalle.body.vecino.estadoValidacion).toBe('Pendiente');
    expect(detalle.body.comprobantes).toHaveLength(2);   // se conserva el anterior
  });
});
