// Configuración de Playwright para ProviEmplea.
// Se ejecuta en local (no en contenedor) porque el bundle del frontend
// apunta a http://localhost:5000/api, fijado al compilar.
import { defineConfig, devices } from '@playwright/test';

export default defineConfig({
  testDir: './tests',
  // El login de la API admite 10 intentos/min por IP: se corre en serie.
  workers: 1,
  fullyParallel: false,
  retries: 0,
  timeout: 30_000,
  expect: { timeout: 10_000 },
  globalSetup: './global-setup.js',
  reporter: [['list'], ['html', { outputFolder: 'playwright-report', open: 'never' }]],
  use: {
    baseURL: process.env.FRONT_URL || 'http://localhost:3000',
    locale: 'es-CL',
    trace: 'retain-on-failure',
    video: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [
    { name: 'chromium', use: { ...devices['Desktop Chrome'] }, testIgnore: /movil\.spec\.js/ },
    // Diseño móvil (BL-120): solo su spec, para no repetir los logins ni los datos de prueba.
    { name: 'mobile', use: { ...devices['Pixel 7'] }, testMatch: /movil\.spec\.js/ },
  ],
});
