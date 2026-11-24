// Páginas públicas: no requieren sesión.
import { test, expect } from '@playwright/test';

test.describe('Páginas públicas', () => {
  test('E2E-01 la landing carga y enlaza al inicio de sesión', async ({ page }) => {
    await page.goto('/');
    await expect(page).toHaveTitle(/.+/);
    await page.getByRole('link', { name: 'Iniciar sesión' }).first().click();
    await expect(page).toHaveURL(/\/login$/);
    await expect(page.locator('#correo')).toBeVisible();
    await expect(page.locator('#password')).toBeVisible();
  });

  test('E2E-02 una ruta inexistente muestra la página 404', async ({ page }) => {
    await page.goto('/ruta-que-no-existe');
    await expect(page.getByRole('heading', { name: '404' })).toBeVisible();
    await expect(page.getByText('Página no encontrada')).toBeVisible();
  });

  test('E2E-03 una ruta privada sin sesión redirige al login', async ({ page }) => {
    await page.goto('/empresa/vitrina');
    await expect(page).toHaveURL(/\/login$/);
  });
});
