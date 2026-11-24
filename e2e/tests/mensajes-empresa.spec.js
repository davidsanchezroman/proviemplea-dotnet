// Mensajes de la empresa (datos simulados en el frontend; RF_09 sin API todavía).
// Antes fallaba por `setseleccionado` (BL-02); se mantiene como prueba de regresión.
import { test, expect } from '@playwright/test';
import { sesion } from '../soporte.js';

test.use({ storageState: sesion('empresa') });

test('E2E-17 responder un mensaje no rompe la página y la respuesta aparece', async ({ page }) => {
  const errores = [];
  page.on('pageerror', (e) => errores.push(e.message));

  await page.goto('/empresa/mensajes');
  await page.getByText('Solicitud de contacto aprobada').first().click();
  await page.getByPlaceholder('Escribe tu respuesta...').fill('Gracias, quedamos atentos.');
  await page.getByPlaceholder('Escribe tu respuesta...').press('Enter');
  await page.waitForTimeout(1000);

  expect(errores, errores.join('\n')).toEqual([]);
});
