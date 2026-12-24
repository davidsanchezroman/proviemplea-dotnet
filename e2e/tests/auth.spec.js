// Inicio de sesión por la interfaz y protección de rutas por rol (RF_01, RF_03, RF_06).
// Cada login por UI consume un intento del límite de 10/min de la API.
import fs from 'node:fs';
import { test, expect } from '@playwright/test';
import {
  DEMO_PASSWORD, EMPRESA_APROBADA, VECINO_APROBADO, credencialesAdmin, sesion,
} from '../soporte.js';

// Sesión guardada del vecino con otra hora de vencimiento (sin login: no gasta intentos).
function sesionQueVence(enMs) {
  const estado = JSON.parse(fs.readFileSync(sesion('vecino'), 'utf8'));
  const item = estado.origins[0].localStorage.find((i) => i.name === 'usuario');
  item.value = JSON.stringify({ ...JSON.parse(item.value), expiraEnUtc: new Date(Date.now() + enMs).toISOString() });
  return estado;
}

async function ingresar(page, email, password) {
  await page.goto('/login');
  await page.locator('#correo').fill(email);
  await page.locator('#password').fill(password);
  await page.locator('button[type="submit"]').click();
}

test.describe('Inicio de sesión', () => {
  test('E2E-04 un correo con formato inválido se rechaza sin llamar a la API', async ({ page }) => {
    let llamadas = 0;
    page.on('request', (r) => { if (r.url().includes('/api/auth/login')) llamadas++; });
    await ingresar(page, 'correo-sin-arroba', 'Cualquiera1!');
    await expect(page.locator('#correo-error')).toBeVisible();
    expect(llamadas).toBe(0);
  });

  test('E2E-05 credenciales incorrectas muestran el error sin recargar la página', async ({ page }) => {
    await ingresar(page, 'no.existe@e2e.invalid', 'ClaveIncorrecta1!');
    await expect(page.getByRole('alert')).toContainText(/incorrect/i, { timeout: 5_000 });
    await expect(page).toHaveURL(/\/login$/);
  });

  test('E2E-23 un vecino rechazado ve el motivo de la OMIL al iniciar sesión', async ({ page }) => {
    // Luis Herrera queda rechazado por demo/cargar-demo.sh; solo se lee, no se modifica.
    await ingresar(page, 'luis.herrera@demo.cl', DEMO_PASSWORD);
    await expect(page.getByRole('alert')).toContainText('fuera de Providencia', { timeout: 5_000 });
  });

  test('E2E-06 la empresa aprobada entra a su panel', async ({ page }) => {
    await ingresar(page, EMPRESA_APROBADA, DEMO_PASSWORD);
    await expect(page).toHaveURL(/\/empresa\/dashboard$/);
    const token = await page.evaluate(() => localStorage.getItem('token'));
    expect(token).toBeTruthy();
  });

  test('E2E-07 el vecino aprobado entra a su panel', async ({ page }) => {
    await ingresar(page, VECINO_APROBADO, DEMO_PASSWORD);
    await expect(page).toHaveURL(/\/talento\/dashboard$/);
  });

  test('E2E-08 el administrador OMIL entra al panel de administración', async ({ page }) => {
    const admin = credencialesAdmin();
    await ingresar(page, admin.email, admin.password);
    await expect(page).toHaveURL(/\/admin\/dashboard$/);
  });

  test('E2E-09 la sesión guardada no contiene datos personales', async ({ page }) => {
    await ingresar(page, VECINO_APROBADO, DEMO_PASSWORD);
    await expect(page).toHaveURL(/\/talento\/dashboard$/);
    const usuario = await page.evaluate(() => localStorage.getItem('usuario'));
    expect(usuario).not.toContain('@');
    expect(Object.keys(JSON.parse(usuario)).sort())
      .toEqual(['debeCambiarClave', 'estadoValidacion', 'expiraEnUtc', 'id_rol', 'id_usuario', 'tipoUsuario']);
  });
});

test.describe('Protección de rutas por rol', () => {
  test.use({ storageState: sesion('vecino') });

  test('E2E-10 un vecino no puede abrir el panel OMIL', async ({ page }) => {
    await page.goto('/admin/dashboard');
    await expect(page).toHaveURL(/\/talento\/dashboard$/);
  });

  test('E2E-11 un vecino no puede abrir la vitrina de empresas', async ({ page }) => {
    await page.goto('/empresa/vitrina');
    await expect(page).toHaveURL(/\/talento\/dashboard$/);
  });
});

// Con sesión activa, /login lleva al panel del rol en vez de mostrar el formulario.
for (const [rol, panel] of [['vecino', 'talento'], ['empresa', 'empresa'], ['admin', 'admin']]) {
  test.describe(`Login con sesión (${rol})`, () => {
    test.use({ storageState: sesion(rol) });

    test(`E2E-75 ${rol} con sesión que abre /login va a su panel`, async ({ page }) => {
      await page.goto('/login');
      await expect(page).toHaveURL(new RegExp(`/${panel}/dashboard$`));
    });
  });
}

test.describe('Identidad en la barra superior', () => {
  // La barra muestra quién inició sesión (pedido del usuario, 08/12); el nombre llega de
  // /api/auth/sesion y no se guarda en localStorage.
  test('E2E-60 la barra muestra nombre y rol sin guardar el nombre en la sesión', async ({ browser }) => {
    for (const [rol, texto] of [
      ['vecino', /Camila Fuentes, Vecino\/a de Providencia/],
      ['empresa', /Ana Representante, Andes Servicios Demo SpA · Administrador/],
    ]) {
      const contexto = await browser.newContext({ storageState: sesion(rol) });
      const page = await contexto.newPage();
      await page.goto(rol === 'vecino' ? '/talento/dashboard' : '/empresa/dashboard');
      await expect(page.getByRole('button', { name: texto })).toBeVisible();
      const usuario = await page.evaluate(() => localStorage.getItem('usuario'));
      expect(usuario).not.toMatch(/Camila|Ana Representante/);
      await contexto.close();
    }
  });
});

test.describe('Vencimiento de la sesión', () => {
  test('E2E-54 la sesión avisa antes de vencer y al vencer vuelve al login', async ({ browser }) => {
    const porVencer = await browser.newContext({ storageState: sesionQueVence(4 * 60_000) });
    const page = await porVencer.newPage();
    await page.goto('/talento/dashboard');
    await expect(page.getByRole('alert').filter({ hasText: 'Tu sesión vence en menos de 5 minutos' })).toBeVisible();
    await expect(page.getByRole('button', { name: /Mi cuenta/ })).toBeVisible();   // sin correo: la sesión no guarda PII
    await porVencer.close();

    const vencida = await browser.newContext({ storageState: sesionQueVence(-1_000) });
    const otra = await vencida.newPage();
    await otra.goto('/talento/dashboard');
    await expect(otra).toHaveURL(/\/login\?sesion=expirada$/);
    await expect(otra.getByRole('status')).toHaveText(/Tu sesión expiró/);
    expect(await otra.evaluate(() => localStorage.getItem('token'))).toBeNull();
    await vencida.close();
  });
});
