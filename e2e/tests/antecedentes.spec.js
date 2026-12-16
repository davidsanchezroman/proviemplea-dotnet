// Antecedentes múltiples (V12): estudios y experiencias del vecino y su versión anónima
// en el CV ciego y la vitrina (RF_02, RF_04, RNF_01). Usa a Camila Fuentes, que
// demo/cargar-demo.sh carga con un estudio y una experiencia.
import { test, expect } from '@playwright/test';
import { API, api, sesion, tokenDe } from '../soporte.js';

test.describe('Antecedentes del vecino', () => {
  test.use({ storageState: sesion('vecino') });

  test('E2E-27 la pantalla de antecedentes lista los estudios y experiencias reales', async ({ page }) => {
    const estudios = page.waitForResponse((r) => r.url().endsWith('/api/vecinos/me/perfil/estudios') && r.status() === 200);
    const experiencias = page.waitForResponse((r) => r.url().endsWith('/api/vecinos/me/perfil/experiencias') && r.status() === 200);
    await page.goto('/talento/antecedentes');
    const [listaEstudios, listaExperiencias] = [await (await estudios).json(), await (await experiencias).json()];
    expect(listaEstudios.length).toBeGreaterThan(0);
    expect(listaExperiencias.length).toBeGreaterThan(0);
    await expect(page.getByText(listaEstudios[0].titulo).first()).toBeVisible();
    await expect(page.getByText(listaExperiencias[0].cargo).first()).toBeVisible();
  });

  test('E2E-28 agregar y eliminar un estudio desde la interfaz', async ({ page }) => {
    const titulo = `Diplomado E2E ${Date.now().toString().slice(-6)}`;
    page.on('dialog', (dialogo) => dialogo.accept()); // confirmación de eliminar
    await page.goto('/talento/antecedentes');
    await page.getByRole('button', { name: 'Agregar estudio' }).click();
    await page.getByLabel('Título o programa').fill(titulo);
    await page.getByLabel('Nivel educacional').selectOption('Técnica');
    await page.getByLabel('Institución').fill('Instituto E2E');
    await page.getByLabel('Fecha de inicio').fill('2024-03-01');
    await page.getByLabel('Fecha de término').fill('2024-12-15');
    const post = page.waitForResponse((r) => r.url().endsWith('/api/vecinos/me/perfil/estudios') && r.request().method() === 'POST');
    await page.getByRole('button', { name: 'Guardar estudio' }).click();
    const creado = await (await post).json().catch(() => null);
    try {
      await expect(page.getByText('Antecedente educacional agregado.')).toBeVisible();
      await expect(page.getByText(titulo)).toBeVisible();

      const borrado = page.waitForResponse((r) => r.url().includes('/api/vecinos/me/perfil/estudios/') && r.request().method() === 'DELETE');
      await page.getByRole('button', { name: `Eliminar ${titulo}` }).click();
      expect((await borrado).status()).toBe(204);
      await expect(page.getByText(titulo)).toHaveCount(0);
    } finally {
      // Si algo falló antes de borrar, el estudio de prueba no queda en el perfil de demo.
      if (creado?.id) await api(tokenDe('vecino'), 'DELETE', `/vecinos/me/perfil/estudios/${creado.id}`);
    }
    expect(creado?.id, 'el POST debe crear el estudio (201)').toBeTruthy();
  });

  test('E2E-29 el CV ciego muestra títulos, cargos y empresa, pero no la institución', async ({ page }) => {
    const token = tokenDe('vecino');
    const estudios = (await api(token, 'GET', '/vecinos/me/perfil/estudios')).body;
    const experiencias = (await api(token, 'GET', '/vecinos/me/perfil/experiencias')).body;

    await page.goto('/talento/cv-ciego');
    await expect(page.getByText(estudios[0].titulo).first()).toBeVisible();
    await expect(page.getByText(experiencias[0].cargo).first()).toBeVisible();
    const texto = await page.locator('main').innerText();
    expect(texto).not.toContain(estudios[0].institucion);
    expect(texto).toContain(experiencias[0].empresa);
  });
});

test.describe('Cursos complementarios', () => {
  test.use({ storageState: sesion('vecino') });

  test('E2E-44 agregar y eliminar un curso complementario desde la interfaz', async ({ page }) => {
    const nombre = `Curso E2E ${'abcdefghij'.split('').sort(() => Math.random() - 0.5).join('').slice(0, 6)}`;
    page.on('dialog', (dialogo) => dialogo.accept()); // confirmación de eliminar
    await page.goto('/talento/antecedentes');
    await page.getByRole('button', { name: 'Agregar curso' }).click();
    await page.getByLabel('Nombre del curso').fill(nombre);
    await page.getByLabel('Año de obtención').fill('2024');
    const post = page.waitForResponse((r) => r.url().endsWith('/api/vecinos/me/perfil/cursos') && r.request().method() === 'POST');
    await page.getByRole('button', { name: 'Guardar curso' }).click();
    const respuesta = await post;
    const creado = await respuesta.json().catch(() => null);
    try {
      expect(respuesta.status()).toBe(201);
      await expect(page.getByText('Curso complementario agregado.')).toBeVisible();
      await expect(page.getByText(nombre)).toBeVisible();

      const borrado = page.waitForResponse((r) => r.url().includes('/api/vecinos/me/perfil/cursos/') && r.request().method() === 'DELETE');
      await page.getByRole('button', { name: `Eliminar ${nombre}` }).click();
      expect((await borrado).status()).toBe(204);
      await expect(page.getByText(nombre)).toHaveCount(0);
    } finally {
      // Si algo falló antes de borrar, el curso de prueba no queda en el perfil de demo.
      if (creado?.id) await api(tokenDe('vecino'), 'DELETE', `/vecinos/me/perfil/cursos/${creado.id}`);
    }
  });

  test('E2E-90 un curso rechazado muestra el motivo de la API, no el título genérico', async ({ page }) => {
    await page.goto('/talento/antecedentes');
    await page.getByRole('button', { name: 'Agregar curso' }).click();
    // DetectorPii rechaza correos en textos que llegan al CV ciego: la API responde 400 con `errors`.
    await page.getByLabel('Nombre del curso').fill('Curso contacto e2e@ejemplo.invalid');
    await page.getByLabel('Año de obtención').fill('2024');
    const post = page.waitForResponse((r) => r.url().endsWith('/api/vecinos/me/perfil/cursos') && r.request().method() === 'POST');
    await page.getByRole('button', { name: 'Guardar curso' }).click();
    const respuesta = await post;
    expect(respuesta.status()).toBe(400);
    const motivo = Object.values((await respuesta.json()).errors ?? {}).flat()[0];
    expect(motivo, 'el 400 debe traer el motivo en errors').toBeTruthy();
    await expect(page.getByRole('alert')).toContainText(motivo);
    await expect(page.getByText('One or more validation errors occurred.')).toHaveCount(0);
  });
});

test.describe('Antecedentes en la vitrina', () => {
  test('E2E-30 la vitrina publica cargos y carrera, sin empleador, descripción ni institución', async () => {
    const vecino = { token: tokenDe('vecino') };
    const perfil = (await api(vecino.token, 'GET', '/vecinos/me/perfil')).body;
    const estudio = (await api(vecino.token, 'GET', '/vecinos/me/perfil/estudios')).body[0];
    const experiencia = (await api(vecino.token, 'GET', '/vecinos/me/perfil/experiencias')).body[0];

    const empresa = { token: tokenDe('empresa') };
    const r = await fetch(`${API}/talentos?carrera=${encodeURIComponent(perfil.carreraOcupacion)}&tamanoPagina=50`, {
      headers: { Authorization: `Bearer ${empresa.token}` },
    });
    expect(r.status).toBe(200);
    const crudo = await r.text();
    const talento = JSON.parse(crudo).resultados.find((t) => t.codigoTalento === perfil.codigoTalento);
    expect(talento, 'Camila debe estar en la vitrina (consentimiento vigente)').toBeTruthy();
    expect(talento.antecedentesEducacionales.map((a) => a.carrera)).toContain(estudio.titulo);
    expect(talento.experienciasLaborales.map((e) => e.cargo)).toContain(experiencia.cargo);
    for (const a of talento.antecedentesEducacionales) expect(Object.keys(a)).not.toContain('institucion');
    // Empleador y descripción quedan para el CV completo (/cv-ciego tras la autorización OMIL, E2E-39/48).
    for (const e of talento.experienciasLaborales) expect(Object.keys(e)).not.toContain('empresa');
    for (const oculto of [estudio.institucion, experiencia.empresa, experiencia.descripcion].filter(Boolean)) {
      expect(crudo).not.toContain(oculto);
    }
  });
});
