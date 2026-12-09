// Solicitudes de información de talentos (PB_12, RF_05) contra el stack real: la empresa aprobada
// pide información de un CV ciego, la solicitud queda en "Pendiente OMIL" sin datos personales y
// solo tras la autorización de la OMIL la empresa recibe el CV ciego, nunca el contacto del vecino
// (la OMIL intermedia, PB_14). Usa un vecino @e2e.invalid
// (prefijo de RUN 3) que se rechaza al terminar; la solicitud se cierra con motivo.
// E2E-65: la OMIL filtra la bandeja por empresa (T-08).
// Las pruebas dependen entre sí: ejecutar el archivo completo, no una sola con --grep.
import { test, expect } from '@playwright/test';
import { api, loginApi, PATRONES_PII, registrarVecinoE2E, sesion, tokenDe } from '../soporte.js';

const CON_LOGIN = 150_000;   // loginApi espera 61 s si choca con el límite de 10 logins/min
const MOTIVO_LIMPIEZA = 'Vecino de prueba E2E, se rechaza al terminar.';
const MOTIVO_CIERRE = 'Solicitud de prueba E2E, se cierra al terminar.';
const RUTA = '/empresas/me/solicitudes-talento';

test.describe.serial('Solicitudes de talento', () => {
  let vecino;
  let tokenVecino;
  let codigo;
  let solicitudId;

  const admin = () => tokenDe('admin');
  const empresa = () => tokenDe('empresa');

  test.beforeAll(async () => {
    test.setTimeout(CON_LOGIN);
    vecino = await registrarVecinoE2E('3');
    // DetectorPii rechaza dígitos y palabras del nombre ("Vecino Prueba E2E"): la carrera usa letras.
    const carrera = `Ocupacion solicitudes ${[...vecino.sufijo].map((d) => 'abcdefghij'[d]).join('')}`;
    ({ token: tokenVecino } = await loginApi(vecino.email, vecino.password));
    const perfil = await api(tokenVecino, 'PUT', '/vecinos/me/perfil', {
      carreraOcupacion: carrera, nivelEducacional: 'Técnica', anosExperiencia: 2, competencias: ['Excel'],
      idiomas: [{ nombre: 'Inglés', nivel: 'Intermedio' }], resumenLaboral: 'Analista con foco en planillas y reportes.',
    });
    expect(perfil.status).toBe(201);
    codigo = perfil.body.codigoTalento;
    expect((await api(tokenVecino, 'POST', '/vecinos/me/perfil/experiencias', {
      cargo: 'Asistente de reportes', empresa: 'Comercial Andina', descripcion: 'Control de planillas de venta.',
      fechaInicio: '2021-03-01', fechaTermino: null, actualmenteTrabajando: true,
    })).status).toBe(201);
    expect((await api(admin(), 'PATCH', `/admin/vecinos/${vecino.id}/estado`, { estado: 'Aprobada' })).status).toBe(200);
  });

  test.afterAll(async () => {
    // Limpieza aunque una prueba falle a medias: cierra la solicitud si sigue en proceso y rechaza al vecino.
    if (solicitudId) {
      const r = await api(admin(), 'PATCH', `/omil/intermediaciones/${solicitudId}/estado`,
        { estado: 'CerradoSinColocacion', observacion: 'Cierre E2E.', motivoCierre: MOTIVO_CIERRE });
      if (r.status !== 200) console.warn(`Limpieza E2E: no se pudo cerrar la solicitud ${solicitudId} (HTTP ${r.status})`);
    }
    if (vecino) {
      const r = await api(admin(), 'PATCH', `/admin/vecinos/${vecino.id}/estado`, { estado: 'Rechazada', motivo: MOTIVO_LIMPIEZA });
      if (r.status !== 200) console.warn(`Limpieza E2E: no se pudo rechazar al vecino ${vecino.id} (HTTP ${r.status})`);
    }
  });

  test('E2E-42 la empresa solicita información de un talento y queda como NuevaSolicitud sin datos personales', async () => {
    // Lotes inválidos: vacío o con el mismo código repetido.
    expect((await api(empresa(), 'POST', RUTA, { codigosTalento: [] })).status).toBe(400);
    expect((await api(empresa(), 'POST', RUTA, { codigosTalento: [codigo, ` ${codigo} `] })).status).toBe(400);
    // Solo una empresa puede solicitar.
    expect((await api(tokenVecino, 'POST', RUTA, { codigosTalento: [codigo] })).status).toBe(403);

    const creada = await api(empresa(), 'POST', RUTA, { codigosTalento: [codigo] });
    solicitudId = creada.body?.[0]?.id;   // antes de las aserciones: la limpieza lo necesita
    expect(creada.status).toBe(201);
    expect(creada.body).toHaveLength(1);
    expect(creada.body[0]).toMatchObject({ codigoTalento: codigo, estado: 'NuevaSolicitud', procesoActivo: true });
    // Sin las fechas: un timestamp con offset podría parecer un RUN para PATRONES_PII.
    const texto = JSON.stringify(creada.body.map(({ fechaSolicitudUtc, ...resto }) => resto));
    expect(texto).not.toContain(vecino.email);
    expect(texto).not.toContain('Vecino Prueba E2E');
    for (const patron of Object.values(PATRONES_PII)) expect(texto).not.toMatch(patron);

    // Mientras el proceso sigue activo no se repite.
    expect((await api(empresa(), 'POST', RUTA, { codigosTalento: [codigo] })).status).toBe(409);
    // Sin autorización de la OMIL no hay CV ciego, y la ruta de contacto directo ya no existe.
    expect((await api(empresa(), 'GET', `${RUTA}/${solicitudId}/cv-ciego`)).status).toBe(403);
    expect((await api(empresa(), 'GET', `${RUTA}/${solicitudId}/contacto`)).status).toBe(404);
  });

  test('E2E-45 la bandeja de la OMIL muestra la solicitud pendiente con la empresa y sin datos del vecino', async ({ browser }) => {
    expect(solicitudId, 'E2E-45 depende de la solicitud creada en E2E-42').toBeDefined();
    const contexto = await browser.newContext({ storageState: sesion('admin') });
    try {
      const page = await contexto.newPage();
      // /admin/solicitudes redirige a la bandeja de intermediación (/admin/seguimiento).
      const lista = page.waitForResponse((r) => r.url().includes('/api/omil/intermediaciones?') && r.status() === 200);
      await page.goto('/admin/solicitudes');
      const datos = await (await lista).json();
      const propia = datos.solicitudes.resultados.find((s) => s.id === solicitudId);
      expect(propia, 'la solicitud de E2E-42 debe estar en la bandeja').toBeTruthy();
      await expect(page.getByText(codigo).first()).toBeVisible();
      await expect(page.locator('article').getByText(propia.razonSocialEmpresa).first()).toBeVisible();
      const texto = await page.locator('main').innerText();
      expect(texto).not.toContain(vecino.email);
      expect(texto).not.toContain('Vecino Prueba E2E');
    } finally {
      await contexto.close();
    }
  });

  test('E2E-65 la OMIL filtra la bandeja por empresa', async ({ browser }) => {
    expect(solicitudId, 'E2E-65 depende de la solicitud creada en E2E-42').toBeDefined();
    const { body } = await api(tokenDe('admin'), 'GET', `/omil/intermediaciones?busqueda=${codigo}`);
    const { empresaId } = body.solicitudes.resultados.find((s) => s.id === solicitudId);
    const contexto = await browser.newContext({ storageState: sesion('admin') });
    try {
      const page = await contexto.newPage();
      await page.goto('/admin/seguimiento');
      const filtrada = page.waitForResponse((r) => r.url().includes(`empresaId=${empresaId}`) && r.status() === 200);
      await page.getByLabel('Empresa', { exact: true }).selectOption(String(empresaId));
      const datos = await (await filtrada).json();
      expect(datos.solicitudes.resultados.length).toBeGreaterThan(0);
      expect(datos.solicitudes.resultados.every((s) => s.empresaId === empresaId)).toBe(true);
      await expect(page.getByText(codigo).first()).toBeVisible();
    } finally {
      await contexto.close();
    }
  });

  test('E2E-43 la OMIL autoriza la solicitud y la empresa recibe el CV ciego sin datos de contacto', async () => {
    expect(solicitudId, 'E2E-43 depende de la solicitud creada en E2E-42').toBeDefined();
    // La empresa no puede autorizarse a sí misma.
    expect((await api(empresa(), 'PATCH', `/admin/solicitudes-talento/${solicitudId}/autorizar`)).status).toBe(403);

    const autorizada = await api(admin(), 'PATCH', `/admin/solicitudes-talento/${solicitudId}/autorizar`);
    expect(autorizada.status).toBe(200);
    expect(autorizada.body).toMatchObject({ id: solicitudId, codigoTalento: codigo, estado: 'EnGestion', procesoActivo: true });
    expect((await api(admin(), 'PATCH', `/admin/solicitudes-talento/${solicitudId}/autorizar`)).status).toBe(409);

    // La OMIL ve la solicitud en su bandeja de pendientes antes de autorizar (ya no está: se autorizó).
    const pendientes = await api(admin(), 'GET', '/admin/solicitudes-talento');
    expect(pendientes.status).toBe(200);
    expect(pendientes.body.map((s) => s.id)).not.toContain(solicitudId);

    const cv = await api(empresa(), 'GET', `${RUTA}/${solicitudId}/cv-ciego`);
    expect(cv.status).toBe(200);
    expect(cv.body).toMatchObject({ codigoTalento: codigo, resumenLaboral: 'Analista con foco en planillas y reportes.' });
    expect(cv.body.idiomas).toEqual([{ nombre: 'Inglés', nivel: 'Intermedio' }]);
    expect(cv.body.experienciasLaborales[0]).toMatchObject({ cargo: 'Asistente de reportes', empresa: 'Comercial Andina' });
    const textoCv = JSON.stringify(cv.body);
    expect(textoCv).not.toContain(vecino.email);
    expect(textoCv).not.toContain('Vecino Prueba E2E');
    expect(Object.keys(cv.body)).not.toContain('email');
    expect(Object.keys(cv.body)).not.toContain('telefono');
    expect(Object.keys(cv.body)).not.toContain('nombreCompleto');

    const detalle = await api(admin(), 'GET', `/omil/intermediaciones/${solicitudId}`);
    expect(detalle.body.bitacora.map((b) => b.estadoNuevo)).toEqual(['NuevaSolicitud', 'EnGestion']);
  });
});
