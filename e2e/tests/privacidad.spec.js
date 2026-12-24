// Privacidad y derechos del titular (V13, Ley 19.628/21.719): consentimiento que controla
// la vitrina, pantalla del titular y resolución de anonimizaciones por la OMIL.
// Los vecinos que se crean usan correos @e2e.invalid y se rechazan al terminar.
import { test, expect } from '@playwright/test';
import { api, estadoAlmacenado, FRONT, loginApi, registrarVecinoE2E, sesion, tokenDe } from '../soporte.js';

// Estas pruebas inician sesión con vecinos nuevos: si chocan con el límite de 10 logins por
// minuto, loginApi espera 61 s y reintenta, así que necesitan más que los 30 s por defecto.
const CON_LOGIN = 150_000;

const MOTIVO_LIMPIEZA = 'Vecino de prueba E2E, se rechaza al terminar.';

async function rechazarCuenta(id) {
  const r = await api(tokenDe('admin'), 'PATCH', `/admin/vecinos/${id}/estado`, { estado: 'Rechazada', motivo: MOTIVO_LIMPIEZA });
  expect(r.status).toBe(200);
}

test.describe('Privacidad del titular', () => {
  test.use({ storageState: sesion('vecino') });

  test('E2E-31 la pantalla de privacidad muestra la política provisoria y las autorizaciones vigentes', async ({ page }) => {
    const estado = page.waitForResponse((r) => r.url().endsWith('/api/consentimientos/me') && r.status() === 200);
    await page.goto('/cuenta/privacidad');
    const consentimientos = await (await estado).json();
    expect(consentimientos.some((c) => c.tipo === 'DatosPersonales' && c.aceptado)).toBe(true);
    await expect(page.getByRole('heading', { name: 'Privacidad y mis datos' })).toBeVisible();
    await expect(page.getByRole('heading', { name: 'Mis autorizaciones' })).toBeVisible();
    await expect(page.getByRole('heading', { name: 'Solicitar anonimización' })).toBeVisible();
    // La política es una muestra no aprobada y la pantalla debe decirlo.
    await expect(page.getByText(/MUESTRA|provisori/i).first()).toBeVisible();
  });
});

test.describe('Consentimiento y vitrina', () => {
  test('E2E-32 revocar el consentimiento saca el perfil de la vitrina', async () => {
    test.setTimeout(CON_LOGIN);
    const vecino = await registrarVecinoE2E('4');
    try {
      // DetectorPii rechaza dígitos (parecen teléfono o RUN) y palabras del nombre ("Vecino Prueba E2E").
      const carrera = `Ocupacion control ${[...vecino.sufijo].map((d) => 'abcdefghij'[d]).join('')}`;
      const { token } = await loginApi(vecino.email, vecino.password);
      const perfil = await api(token, 'PUT', '/vecinos/me/perfil', {
        carreraOcupacion: carrera, nivelEducacional: 'Técnica', anosExperiencia: 2, competencias: ['SQL'], idiomas: [],
      });
      expect(perfil.status).toBe(201); // el primer PUT crea el perfil
      expect((await api(tokenDe('admin'), 'PATCH', `/admin/vecinos/${vecino.id}/estado`, { estado: 'Aprobada' })).status).toBe(200);

      const buscar = async () => (await api(tokenDe('empresa'), 'GET', `/talentos?carrera=${encodeURIComponent(carrera)}`)).body;
      expect((await buscar()).totalResultados).toBe(1);

      const revocado = await api(token, 'PUT', '/consentimientos/me/datos-personales', { acepta: false });
      expect(revocado.status).toBe(200);
      expect((await buscar()).totalResultados).toBe(0);
    } finally {
      await rechazarCuenta(vecino.id); // limpieza aunque falle una verificación
    }
  });
});

test.describe('Anonimización (panel OMIL)', () => {
  test.use({ storageState: sesion('admin') });

  test('E2E-33 la OMIL rechaza una solicitud de anonimización y la cuenta vuelve a estar activa', async ({ page }) => {
    test.setTimeout(CON_LOGIN);
    const vecino = await registrarVecinoE2E('5');
    try {
      const { token } = await loginApi(vecino.email, vecino.password);
      const solicitud = await api(token, 'POST', '/usuarios/me/anonimizacion');
      expect(solicitud.status).toBe(202);

      await page.goto('/admin/anonimizaciones');
      const fila = page.locator('li', { hasText: `Usuario interno #${vecino.id}` });
      await expect(fila).toBeVisible();
      await fila.getByRole('button', { name: 'Rechazar' }).click();
      await page.getByLabel('Motivo de la decisión').fill('Existe una obligación legal de conservar los datos.');
      const patch = page.waitForResponse((r) => r.url().includes(`/api/admin/anonimizaciones/${solicitud.body.id}`));
      await page.getByRole('button', { name: 'Registrar rechazo' }).click();
      expect((await patch).status()).toBe(200);
      await expect(fila).toHaveCount(0);

      // Antes de la corrección (BL-42) la cuenta quedaba desactivada para siempre.
      const deNuevo = await loginApi(vecino.email, vecino.password);
      expect(deNuevo.token).toBeTruthy();
    } finally {
      await rechazarCuenta(vecino.id); // limpieza aunque falle una verificación
    }
  });
});

test.describe('Cambio de contraseña', () => {
  for (const rol of ['vecino', 'empresa', 'admin']) {
    test(`E2E-77 el menú de la cuenta lleva al cambio de contraseña (${rol})`, async ({ browser }) => {
      const contexto = await browser.newContext({ storageState: sesion(rol) });
      const page = await contexto.newPage();
      const abrir = async () => {
        await page.getByRole('button', { name: /^Mi cuenta/ }).click();
        await page.getByRole('link', { name: 'Cambiar contraseña' }).click();
        await expect(page.getByLabel('Contraseña actual')).toBeFocused();
        await page.waitForLoadState('networkidle');
        await expect(page.getByLabel('Contraseña actual')).toBeInViewport();
      };
      await page.goto(`${FRONT}/${{ vecino: 'talento', empresa: 'empresa', admin: 'admin' }[rol]}/dashboard`);
      await abrir();
      // También funciona si ya se está en la página, más arriba.
      await page.evaluate(() => { document.activeElement.blur(); window.scrollTo(0, 0); });
      await abrir();
      await contexto.close();
    });
  }

  test('E2E-52 el titular cambia su contraseña y vuelve a ingresar con la nueva', async ({ browser }) => {
    test.setTimeout(CON_LOGIN);
    const vecino = await registrarVecinoE2E('2');
    try {
      const contexto = await browser.newContext({ storageState: estadoAlmacenado(await loginApi(vecino.email, vecino.password)) });
      const page = await contexto.newPage();
      await page.goto(`${FRONT}/cuenta/privacidad`);
      const seccion = page.getByRole('region', { name: 'Cambiar contraseña' });
      const nueva = 'OtraClaveE2E2026!';

      // La actual errónea la rechaza la API y el error queda junto al campo.
      await seccion.getByLabel('Contraseña actual').fill('NoEsMiClave2026!');
      await seccion.getByLabel(/Contraseña nueva/).fill(nueva);
      await seccion.getByLabel('Repite la contraseña nueva').fill(nueva);
      await seccion.getByRole('button', { name: 'Cambiar contraseña' }).click();
      await expect(seccion.locator('#clave-contrasenaActual-error')).toBeVisible();

      await seccion.getByLabel('Contraseña actual').fill(vecino.password);
      await seccion.getByRole('button', { name: 'Cambiar contraseña' }).click();
      await expect(seccion.getByRole('status')).toHaveText(/Tu contraseña fue cambiada/);
      await contexto.close();

      await expect(loginApi(vecino.email, vecino.password)).rejects.toThrow(/HTTP 401/);
      expect((await loginApi(vecino.email, nueva)).token).toBeTruthy();
    } finally {
      await rechazarCuenta(vecino.id);
    }
  });
});

test.describe('Anonimización desde la pantalla del titular', () => {
  test('E2E-59 al solicitar la anonimización se cierra la sesión y el login lo explica', async ({ browser }) => {
    test.setTimeout(CON_LOGIN);
    const vecino = await registrarVecinoE2E('9');
    try {
      const contexto = await browser.newContext({ storageState: estadoAlmacenado(await loginApi(vecino.email, vecino.password)) });
      const page = await contexto.newPage();
      await page.goto(`${FRONT}/cuenta/privacidad`);
      page.once('dialog', (dialogo) => dialogo.accept());   // confirmación del navegador
      await page.getByRole('button', { name: 'Enviar solicitud a la OMIL' }).click();

      // La cuenta queda bloqueada y su token ya no sirve (PB_20 A6): la sesión se cierra con aviso.
      await expect(page).toHaveURL(/\/login\?anonimizacion=solicitada/);
      await expect(page.getByRole('status')).toContainText('solicitud de anonimización fue enviada');
      expect(await page.evaluate(() => localStorage.getItem('token'))).toBeNull();
      await contexto.close();
    } finally {
      // Limpieza: la OMIL rechaza la solicitud (reactiva la cuenta) y luego se rechaza al vecino.
      const pendientes = await api(tokenDe('admin'), 'GET', '/admin/anonimizaciones');
      const solicitud = (pendientes.body || []).find((s) => s.usuarioId === vecino.id);
      if (solicitud) {
        await api(tokenDe('admin'), 'PATCH', `/admin/anonimizaciones/${solicitud.id}`,
          { completar: false, motivo: 'Solicitud de prueba E2E, se rechaza al terminar.' });
      }
      await rechazarCuenta(vecino.id);
    }
  });
});
