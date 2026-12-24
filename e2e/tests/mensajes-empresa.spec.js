// Mensajería de la empresa: sin API todavía (RF_09, BL-04). Desde el 06/12 la pantalla simulada
// se retiró para no mostrar conversaciones inventadas; la ruta lleva al dashboard.
import { test, expect } from '@playwright/test';
import { sesion } from '../soporte.js';

test.use({ storageState: sesion('empresa') });

test('E2E-17 la empresa no ve mensajes ni avisos simulados', async ({ page }) => {
  await page.goto('/empresa/mensajes');
  await expect(page).toHaveURL(/\/empresa\/dashboard$/);
  await expect(page.getByRole('link', { name: 'Mensajes' })).toHaveCount(0);

  await page.getByRole('button', { name: /Notificaciones/ }).click();
  await expect(page.getByText('No hay notificaciones.')).toBeVisible();
});
