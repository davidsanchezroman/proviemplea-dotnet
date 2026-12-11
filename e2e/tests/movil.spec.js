// Diseño móvil (BL-120): bajo 1024 px el Sidebar se reemplaza por un menú
// desplegable y las tablas se apilan como tarjetas. Solo lee: no crea datos.
// Corre en el proyecto "mobile" (Pixel 7) de playwright.config.js.
import { test, expect } from '@playwright/test';
import { sesion } from '../soporte.js';

const roles = {
  vecino: { inicio: '/talento/dashboard', destino: 'Mi Perfil', ruta: '/talento/perfil' },
  empresa: { inicio: '/empresa/dashboard', destino: 'Vitrina', ruta: '/empresa/vitrina' },
  admin: { inicio: '/admin/dashboard', destino: 'Talentos', ruta: '/admin/talentos' },
};

const sinDesborde = async (page) => {
  const { sw, w } = await page.evaluate(() => ({
    sw: document.documentElement.scrollWidth, w: document.documentElement.clientWidth,
  }));
  expect(sw, 'la página no debe desplazarse en horizontal').toBeLessThanOrEqual(w);
};

for (const [rol, { inicio, destino, ruta }] of Object.entries(roles)) {
  test.describe(`móvil ${rol}`, () => {
    test.use({ storageState: sesion(rol) });

    test(`E2E-70 ${rol}: el menú móvil navega y se cierra`, async ({ page }) => {
      await page.goto(inicio);
      await expect(page.getByRole('complementary', { name: 'Navegación lateral' })).toBeHidden();
      const abrir = page.getByRole('button', { name: 'Abrir menú de navegación' });
      await abrir.click();
      const menu = page.getByRole('dialog', { name: 'Menú de navegación' });
      await expect(menu).toBeVisible();
      await expect(menu.getByRole('link').first()).toBeFocused();
      await page.keyboard.press('Escape');
      await expect(menu).toBeHidden();
      await expect(abrir).toBeFocused();

      await abrir.click();
      await menu.getByRole('link', { name: destino, exact: true }).click();
      await expect(page).toHaveURL(ruta);
      await expect(menu).toBeHidden();
      await sinDesborde(page);
    });
  });
}

test.describe('móvil tablas', () => {
  test.use({ storageState: sesion('admin') });

  test('E2E-71 las tablas OMIL se ven como tarjetas con sus acciones', async ({ page }) => {
    for (const ruta of ['/admin/talentos', '/admin/empresas']) {
      await page.goto(ruta);
      const fila = page.getByRole('row').filter({ has: page.getByRole('link', { name: 'Ver' }) }).first();
      await expect(fila).toBeVisible();
      // La cabecera queda solo para lectores de pantalla (sr-only).
      await expect(page.locator('thead')).toHaveCSS('position', 'absolute');
      // La acción queda dentro de la pantalla, no cortada a la derecha.
      const caja = await fila.getByRole('link', { name: 'Ver' }).boundingBox();
      expect(caja.x + caja.width).toBeLessThanOrEqual(page.viewportSize().width);
      await sinDesborde(page);
    }
  });
});

test.describe('móvil sin desborde', () => {
  const rutas = {
    vecino: ['/talento/perfil', '/talento/cv-ciego', '/talento/solicitudes', '/cuenta/privacidad'],
    empresa: ['/empresa/vitrina', '/empresa/seguimiento', '/empresa/perfil', '/empresa/equipo'],
    admin: ['/admin/seguimiento', '/admin/estadisticas', '/admin/exportacion', '/admin/anonimizaciones'],
  };
  for (const [rol, lista] of Object.entries(rutas)) {
    test.describe(rol, () => {
      test.use({ storageState: sesion(rol) });
      for (const ancho of [360, 768]) {
        test(`E2E-72 ${rol} a ${ancho} px no se desplaza en horizontal`, async ({ page }) => {
          await page.setViewportSize({ width: ancho, height: 800 });
          for (const ruta of lista) {
            await page.goto(ruta);
            await page.waitForLoadState('networkidle');
            await sinDesborde(page);
          }
        });
      }
    });
  }
});

test('E2E-76 la landing a 360 px apila métricas y CV ciego sin desborde', async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 800 });
  await page.goto('/');
  const pares = [
    [page.getByText('Vecinos registrados', { exact: true }).locator('xpath=../..'),
      page.getByText('Empresas activas', { exact: true }).locator('xpath=../..')],
    [page.getByText('❌ Se oculta').locator('xpath=..'), page.getByText('✔ Se muestra').locator('xpath=..')],
  ];
  for (const [a, b] of pares) {
    const [ca, cb] = [await a.boundingBox(), await b.boundingBox()];
    expect(cb.x, 'apiladas en una columna').toBe(ca.x);
    expect(cb.y).toBeGreaterThan(ca.y);
    for (const caja of [a, b]) {
      // El texto no sale de la caja (12.000+, "Disponibilidad").
      expect(await caja.evaluate((el) => el.scrollWidth <= el.clientWidth)).toBe(true);
    }
  }
  await sinDesborde(page);
});

test('E2E-77 la tarjeta del hero a 280 px y letra al 125 % no se desborda', async ({ page }) => {
  await page.setViewportSize({ width: 280, height: 800 });
  await page.goto('/');
  // Simula la letra grande del sistema en el celular.
  await page.evaluate(() => { document.documentElement.style.fontSize = '125%'; });
  const fuera = await page.getByText('Selección justa').locator('xpath=..').evaluate((c) => {
    const r = c.getBoundingClientRect();
    return [...c.querySelectorAll('*')].filter((e) => {
      const q = e.getBoundingClientRect();
      return q.right > r.right + 0.5 || q.left < r.left - 0.5;
    }).map((e) => e.textContent.trim().slice(0, 30));
  });
  expect(fuera, 'texto fuera de la tarjeta').toEqual([]);
});

test.describe('escritorio desde 1024 px', () => {
  test.use({ storageState: sesion('admin'), viewport: { width: 1024, height: 768 }, isMobile: false, hasTouch: false });

  test('E2E-73 a 1024 px se mantiene el Sidebar y no hay botón de menú', async ({ page }) => {
    await page.goto('/admin/talentos');
    await expect(page.getByRole('complementary', { name: 'Navegación lateral' })).toBeVisible();
    await expect(page.getByRole('button', { name: 'Abrir menú de navegación' })).toBeHidden();
    await expect(page.locator('thead')).toHaveCSS('position', 'static');
  });
});
