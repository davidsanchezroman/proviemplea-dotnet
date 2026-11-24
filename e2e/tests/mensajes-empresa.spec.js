// Errores conocidos del frontend, documentados como pruebas que DEBEN fallar
// (test.fail). Cuando se corrijan, Playwright avisará que "pasó inesperadamente"
// y habrá que quitar el test.fail.
import { test, expect } from '@playwright/test';
import { sesion } from '../soporte.js';

test.use({ storageState: sesion('empresa') });

test('E2E-17 [bug conocido] responder un mensaje no rompe la página (MensajesEmpresa.jsx:134)', async ({ page }) => {
  test.fail(true, 'setseleccionado no está definido: ReferenceError al enviar la respuesta');

  const errores = [];
  page.on('pageerror', (e) => errores.push(e.message));

  await page.goto('/empresa/mensajes');
  await page.getByText('Solicitud de contacto aprobada').first().click();
  await page.getByPlaceholder('Escribe tu respuesta...').fill('Gracias, quedamos atentos.');
  await page.getByPlaceholder('Escribe tu respuesta...').press('Enter');
  await page.waitForTimeout(1000);

  expect(errores, errores.join('\n')).toEqual([]);
});
