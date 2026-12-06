// Vitrina inversa con CV ciego (RF_02, RF_04, RNF_01, RNF_02).
import { test, expect } from '@playwright/test';
import { PATRONES_PII, sesion } from '../soporte.js';

test.use({ storageState: sesion('empresa') });

// Vitrina resumida (acuerdo OMIL 26/11, PB_14): resumen, idiomas con nivel, formación y cargos con años.
// Empleador, descripción y cursos solo por /cv-ciego con la solicitud autorizada; nunca institución ni PII.
const CLAVES_PERMITIDAS = [
  'anosExperiencia', 'antecedentesEducacionales', 'carreraOcupacion', 'codigoTalento', 'competencias',
  'discapacidadLey21015', 'experienciasLaborales', 'idiomas', 'nivelEducacional', 'rangoRenta',
  'resumenLaboral',
];
const CLAVES_EXPERIENCIA = ['actualmenteTrabajando', 'anioInicio', 'anioTermino', 'cargo'];

test.describe('Vitrina de talentos (empresa aprobada)', () => {
  test('E2E-12 lista talentos anónimos con código TAL y sin PII', async ({ page }) => {
    const respuesta = page.waitForResponse((r) => r.url().includes('/api/talentos') && r.status() === 200);
    await page.goto('/empresa/vitrina');
    const datos = await (await respuesta).json();

    expect(datos.totalResultados).toBeGreaterThan(0);
    for (const talento of datos.resultados) {
      // RNF_01: la API solo entrega campos profesionales.
      expect(Object.keys(talento).every((k) => CLAVES_PERMITIDAS.includes(k))).toBe(true);
      expect(talento.codigoTalento).toMatch(/^TAL-\d+/);
      for (const exp of talento.experienciasLaborales) expect(Object.keys(exp).sort()).toEqual(CLAVES_EXPERIENCIA);
    }

    const primero = datos.resultados[0].codigoTalento;
    await expect(page.getByText(primero).first()).toBeVisible();

    const texto = await page.locator('main, body').first().innerText();
    expect(texto).not.toMatch(PATRONES_PII.correo);
    expect(texto).not.toMatch(PATRONES_PII.telefono);
    expect(texto).not.toMatch(PATRONES_PII.run);
    // Nombres de vecinos de demo que nunca deben verse en la vitrina.
    for (const nombre of ['Camila Fuentes', 'Jorge Muñoz', 'Pedro Soto']) {
      expect(texto).not.toContain(nombre);
    }
  });

  test('E2E-13 la búsqueda por carrera filtra sin distinguir tildes', async ({ page }) => {
    await page.goto('/empresa/vitrina');
    await page.waitForResponse((r) => r.url().includes('/api/talentos'));

    const filtrada = page.waitForResponse((r) => r.url().includes('carrera=tecnico'));
    await page.getByPlaceholder('Buscar por carrera o especialidad...').fill('tecnico');
    await page.getByRole('button', { name: 'Buscar' }).click();
    const datos = await (await filtrada).json();

    expect(datos.totalResultados).toBeGreaterThan(0);
    for (const t of datos.resultados) {
      expect(t.carreraOcupacion.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLowerCase())
        .toContain('tecnico');
    }
    await expect(page.getByText(datos.resultados[0].carreraOcupacion).first()).toBeVisible();
  });

  test('E2E-14 la búsqueda responde en menos de 1,2 s (RNF_02)', async ({ page }) => {
    await page.goto('/empresa/vitrina');
    await page.waitForResponse((r) => r.url().includes('/api/talentos'));
    const inicio = Date.now();
    const filtrada = page.waitForResponse((r) => r.url().includes('carrera=analista'));
    await page.getByPlaceholder('Buscar por carrera o especialidad...').fill('analista');
    await page.getByRole('button', { name: 'Buscar' }).click();
    await filtrada;
    expect(Date.now() - inicio).toBeLessThan(1200);
  });

  test('E2E-21 "Solicitar intermediación OMIL" está habilitado (PB_12) y no abre alertas', async ({ page }) => {
    const dialogos = [];
    page.on('dialog', (d) => { dialogos.push(d.message()); d.dismiss(); });
    await page.goto('/empresa/vitrina');
    const boton = page.getByRole('button', { name: 'Solicitar intermediación OMIL' }).first();
    await expect(boton).toBeEnabled();
    await expect(page.getByRole('button', { name: 'Solicitar (próximamente)' })).toHaveCount(0);
    expect(dialogos).toEqual([]);
  });

  test('E2E-22 el filtro de nivel educacional usa los valores con tilde de la API', async ({ page }) => {
    await page.goto('/empresa/vitrina');
    const nivel = page.locator('select').first();
    await expect(nivel.locator('option[value="Técnica"]')).toHaveCount(1);
    await expect(nivel.locator('option[value="Básica"]')).toHaveCount(1);
    await nivel.selectOption('Técnica');
    const respuesta = page.waitForResponse((r) => r.url().includes('/api/talentos') && r.status() === 200);
    await page.getByRole('button', { name: 'Buscar' }).click();
    const datos = await (await respuesta).json();
    expect(datos.resultados.length).toBeGreaterThan(0);
    for (const t of datos.resultados) expect(t.nivelEducacional).toBe('Técnica');
  });
});
