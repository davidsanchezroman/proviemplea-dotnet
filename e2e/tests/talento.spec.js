// Portal del vecino aprobado (RF_01, RF_02). Solo lectura: el intento con PII
// lo rechaza la API (400), así que el perfil de demo no cambia.
import { test, expect } from '@playwright/test';
import { API, api, sesion, tokenDe } from '../soporte.js';

test.use({ storageState: sesion('vecino') });

test.describe('Portal del vecino', () => {
  test('E2E-18 un vecino aprobado no ve el aviso de cuenta pendiente', async ({ page }) => {
    await page.goto('/talento/dashboard');
    await expect(page.getByText('Bienvenido/a')).toBeVisible();
    await expect(page.getByText('Cuenta pendiente de validación')).toHaveCount(0);
  });

  test('E2E-19 "Mi CV Ciego" muestra el mismo código TAL que la vitrina', async ({ page }) => {
    const respuesta = page.waitForResponse((r) => r.url().endsWith('/api/vecinos/me/perfil') && r.status() === 200);
    await page.goto('/talento/cv-ciego');
    const perfil = await (await respuesta).json();
    await expect(page.getByRole('heading', { name: perfil.codigoTalento })).toBeVisible();
    await expect(page.getByText(perfil.carreraOcupacion).first()).toBeVisible();
    // Antes mostraba un código aleatorio "PVD-2026-xxx" que cambiaba al recargar.
    await expect(page.getByText(/PVD-2026/)).toHaveCount(0);
  });

  test('E2E-20 el perfil muestra el motivo real cuando se escribe un teléfono (DetectorPii)', async ({ page }) => {
    await page.goto('/talento/completar-perfil');
    await expect(page.locator('select[name="nivelEducacional"] option[value="Técnica"]')).toHaveCount(1);

    const idioma = page.getByLabel('Idioma 1', { exact: true });
    await expect(idioma).not.toHaveValue('');
    const tokenAntes = await page.evaluate(() => localStorage.getItem('token'));
    const original = await fetch(`${API}/vecinos/me/perfil`, { headers: { Authorization: `Bearer ${tokenAntes}` } })
      .then((r) => r.json()).then((p) => p.idiomas);
    await idioma.fill('Llamar al +56 9 1234 5678');
    const put = page.waitForResponse((r) => r.url().includes('/api/vecinos/me/perfil') && r.request().method() === 'PUT');
    await page.getByRole('button', { name: 'Guardar perfil' }).click();
    expect((await put).status()).toBe(400);
    // V17: el motivo por idioma es genérico, para no repetir en pantalla el texto con PII.
    await expect(page.getByText(/Un idioma incluye datos personales/)).toBeVisible();

    // El perfil guardado no cambió.
    const token = await page.evaluate(() => localStorage.getItem('token'));
    const perfil = await fetch(`${API}/vecinos/me/perfil`, { headers: { Authorization: `Bearer ${token}` } })
      .then((r) => r.json());
    expect(perfil.idiomas).toEqual(original);
  });

  test('E2E-25 "Mi Perfil" muestra el perfil real y el estado de la cuenta', async ({ page }) => {
    const respuesta = page.waitForResponse((r) => r.url().endsWith('/api/vecinos/me/perfil') && r.status() === 200);
    await page.goto('/talento/perfil');
    const perfil = await (await respuesta).json();
    await expect(page.getByText(`Código de talento ${perfil.codigoTalento}`)).toBeVisible();
    await expect(page.getByText('Cuenta validada por la OMIL')).toBeVisible();
    await expect(page.getByText('Pendiente de validación')).toHaveCount(0);
    for (const competencia of perfil.competencias) {
      await expect(page.getByText(competencia, { exact: true })).toBeVisible();
    }
    // Camila tiene los cinco datos del CV ciego completos.
    await expect(page.getByText('100%')).toBeVisible();
  });

  test('E2E-55 los indicadores del panel coinciden con las solicitudes del vecino en la API', async ({ page }) => {
    // ponytail: compara solo la primera página (50); el panel suma todas. Basta con los datos de demo.
    const r = await api(tokenDe('vecino'), 'GET', '/vecinos/me/intermediaciones?pagina=1&tamanoPagina=50');
    expect(r.status).toBe(200);
    const solicitudes = r.body.resultados;
    const esperado = {
      'Empresas interesadas': new Set(solicitudes.map((s) => s.razonSocialEmpresa)).size,
      'Procesos activos': solicitudes.filter((s) => s.procesoActivo).length,
      'Derivadas a empresa': solicitudes.filter((s) => s.estado === 'DerivadoEmpresa').length,
      'Total solicitudes': r.body.totalResultados,
    };
    await page.goto('/talento/dashboard');
    for (const [indicador, valor] of Object.entries(esperado)) {
      await expect(page.getByText(indicador, { exact: true }).locator('..').locator('..')).toContainText(String(valor));
    }
    await expect(page.getByText('Veces visto mi CV')).toHaveCount(0);   // no había un dato real detrás
  });

  test('E2E-91 el panel no ofrece "Historial de procesos" y la ruta antigua lleva a Mis solicitudes', async ({ page }) => {
    await page.goto('/talento/dashboard');
    await expect(page.getByText('Mis solicitudes', { exact: true })).toBeVisible();
    // La tarjeta repetía "Mis solicitudes": su ruta ya redirigía allí y la página quedó sin uso.
    await expect(page.getByText('Historial de procesos')).toHaveCount(0);
    await page.goto('/talento/historial');   // enlaces o marcadores antiguos
    await expect(page).toHaveURL(/\/talento\/solicitudes$/);
  });

  test('E2E-93 la pretensión de renta solo admite dígitos y no tiene flechas', async ({ page }) => {
    await page.goto('/talento/completar-perfil');
    const renta = page.getByLabel('Pretensión de renta en pesos');
    await expect(renta).toHaveAttribute('type', 'text');   // con type="number" aparecían flechas que avanzaban de 1 en 1
    await renta.fill('');
    await renta.pressSequentially('12a.3-4 5$67');
    await expect(renta).toHaveValue('1234567');
    // No se guarda: el perfil de demo no cambia.
  });
});
