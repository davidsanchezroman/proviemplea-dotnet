// Seguimiento de solicitudes de talento (PB_16 sobre la intermediación OMIL): la OMIL mueve los
// estados hasta Colocado, el talento sale de la vitrina y puede volver a publicarse; la OMIL
// consulta la bitácora y las estadísticas. Se ejecuta en serie sobre un vecino @e2e.invalid que se
// rechaza al terminar. Deja una colocación ficticia en la BD local (cuenta en las métricas).
// Las pruebas dependen entre sí: ejecutar el archivo completo, no una sola con --grep.
import { test, expect } from '@playwright/test';
import { api, estadoAlmacenado, FRONT, loginApi, PATRONES_PII, registrarVecinoE2E, tokenDe } from '../soporte.js';

// Inician sesión con un vecino nuevo: loginApi espera 61 s si choca con el límite de logins.
const CON_LOGIN = 150_000;
const MOTIVO_LIMPIEZA = 'Vecino de prueba E2E, se rechaza al terminar.';
const MOTIVO_CIERRE = 'La empresa cerró el proceso de prueba E2E.';

test.describe.serial('Etapas de solicitudes de talento', () => {
  let vecino;
  let sesionVecino;
  let tokenVecino;
  let codigo;
  let carrera;
  let contratada;
  let segunda;

  const admin = () => tokenDe('admin');
  const empresa = () => tokenDe('empresa');
  const enVitrina = async () =>
    (await api(empresa(), 'GET', `/talentos?carrera=${encodeURIComponent(carrera)}`)).body.totalResultados;
  const solicitar = async () => {
    const r = await api(empresa(), 'POST', '/empresas/me/solicitudes-talento', { codigosTalento: [codigo] });
    expect(r.status).toBe(201);
    return r.body[0].id;
  };
  const estado = (id, nuevo, motivoCierre) =>
    api(admin(), 'PATCH', `/omil/intermediaciones/${id}/estado`,
      { estado: nuevo, observacion: `Cambio E2E a ${nuevo}.`, ...(motivoCierre ? { motivoCierre } : {}) });

  test.beforeAll(async () => {
    test.setTimeout(CON_LOGIN);
    vecino = await registrarVecinoE2E('6');
    // DetectorPii rechaza dígitos y palabras del nombre ("Vecino Prueba E2E"): la carrera usa letras.
    carrera = `Ocupacion etapas ${[...vecino.sufijo].map((d) => 'abcdefghij'[d]).join('')}`;
    sesionVecino = await loginApi(vecino.email, vecino.password);
    tokenVecino = sesionVecino.token;
    // Regla OMIL (17/12): sin autorizar el contacto el caso no se deriva.
    expect((await api(tokenVecino, 'PUT', '/consentimientos/me/contacto-empresas', { acepta: true })).status).toBe(200);
    const perfil = await api(tokenVecino, 'PUT', '/vecinos/me/perfil', {
      carreraOcupacion: carrera, nivelEducacional: 'Técnica', anosExperiencia: 3, competencias: ['SQL'], idiomas: [],
    });
    expect(perfil.status).toBe(201);
    codigo = perfil.body.codigoTalento;
    expect((await api(admin(), 'PATCH', `/admin/vecinos/${vecino.id}/estado`, { estado: 'Aprobada' })).status).toBe(200);
  });

  test.afterAll(async () => {
    // Limpieza aunque una prueba falle a medias: cierra toda solicitud que siga en proceso
    // (un proceso ya terminado responde 409) y rechaza la cuenta de prueba.
    for (const id of [contratada, segunda].filter(Boolean)) await estado(id, 'CerradoSinColocacion', MOTIVO_CIERRE);
    if (vecino) {
      const r = await api(admin(), 'PATCH', `/admin/vecinos/${vecino.id}/estado`, { estado: 'Rechazada', motivo: MOTIVO_LIMPIEZA });
      expect(r.status).toBe(200);
    }
  });

  test('E2E-34 la OMIL lleva una solicitud hasta Colocado y el talento sale de la vitrina', async () => {
    expect(await enVitrina()).toBe(1);
    contratada = await solicitar();
    const cv = () => api(empresa(), 'GET', `/empresas/me/solicitudes-talento/${contratada}/cv-ciego`);
    expect((await cv()).status).toBe(403);   // NuevaSolicitud: aún sin gestión OMIL
    expect((await api(admin(), 'PATCH', `/admin/solicitudes-talento/${contratada}/autorizar`)).status).toBe(200);
    expect((await cv()).status).toBe(200);   // EnGestion
    expect((await estado(contratada, 'DerivadoEmpresa')).status).toBe(200);
    expect((await cv()).status).toBe(200);   // DerivadoEmpresa

    const colocacion = await estado(contratada, 'Colocado');
    expect(colocacion.status).toBe(200);
    expect(colocacion.body.procesoActivo).toBe(false);
    expect(await enVitrina()).toBe(0);
    // Terminado el proceso, la empresa ya no ve el CV ciego.
    expect((await cv()).status).toBe(403);
    // Un talento colocado no puede volver a solicitarse.
    expect((await api(empresa(), 'POST', '/empresas/me/solicitudes-talento', { codigosTalento: [codigo] })).status).toBe(400);
  });

  test('E2E-50 el vecino colocado ve el aviso y vuelve a publicarse desde su panel', async ({ browser }) => {
    const perfil = await api(tokenVecino, 'GET', '/vecinos/me/perfil');
    expect(perfil.body.disponible).toBe(false);
    // La contratación solo la registra la OMIL: el vecino no puede marcarse no disponible.
    expect((await api(tokenVecino, 'PATCH', '/vecinos/me/perfil/disponibilidad', { disponible: false })).status).toBe(400);

    const contexto = await browser.newContext({ storageState: estadoAlmacenado(sesionVecino) });
    const page = await contexto.newPage();
    await page.goto(`${FRONT}/talento/dashboard`);
    const aviso = page.getByRole('status').filter({ hasText: 'Registramos tu contratación' });
    await expect(aviso).toBeVisible();
    await aviso.getByRole('button', { name: 'Volver a publicar mi perfil' }).click();
    await expect(aviso).toBeHidden();
    await page.goto(`${FRONT}/talento/perfil`);
    await expect(page.getByText(carrera).first()).toBeVisible();   // perfil ya cargado
    await expect(page.getByText('Registramos tu contratación')).toHaveCount(0);
    await contexto.close();

    expect((await api(tokenVecino, 'GET', '/vecinos/me/perfil')).body.disponible).toBe(true);
    expect(await enVitrina()).toBe(1);
  });

  test('E2E-35 tras volver a publicarse, una nueva solicitud se cierra con motivo', async () => {
    segunda = await solicitar();
    expect((await estado(segunda, 'CerradoSinColocacion')).status).toBe(400);   // cerrar exige motivo
    expect((await estado(segunda, 'DerivadoEmpresa')).status).toBe(409);        // falta pasar por EnGestion
    expect((await estado(segunda, 'CerradoSinColocacion', MOTIVO_CIERRE)).status).toBe(200);
  });

  test('E2E-36 la OMIL consulta la bitácora y las estadísticas', async () => {
    const detalle = await api(admin(), 'GET', `/omil/intermediaciones/${contratada}`);
    expect(detalle.status).toBe(200);
    expect(detalle.body.estado).toBe('Colocado');
    // E2E-35 lo volvió a publicar, así que el detalle trae CV; el caso sin CV lo cubre xUnit.
    // La entrega del contacto al derivar queda en la bitácora sin cambio de estado (regla OMIL 17/12).
    expect(detalle.body.bitacora.map((b) => b.estadoNuevo))
      .toEqual(['NuevaSolicitud', 'EnGestion', 'DerivadoEmpresa', null, 'Colocado']);

    const colocadas = await api(admin(), 'GET', '/omil/intermediaciones?estado=Colocado&tamanoPagina=50');
    expect(colocadas.status).toBe(200);
    expect(colocadas.body.solicitudes.resultados.every((s) => s.estado === 'Colocado')).toBe(true);

    const stats = await api(admin(), 'GET', '/admin/estadisticas');
    expect(stats.status).toBe(200);
    expect(Object.keys(stats.body.solicitudesPorEstado))
      .toEqual(['NuevaSolicitud', 'EnGestion', 'DerivadoEmpresa', 'Colocado', 'CerradoSinColocacion']);
    expect(stats.body.contratados).toBeGreaterThanOrEqual(1);
    expect(stats.body.solicitudesPorEstado.Colocado).toBe(stats.body.contratados);
    // Las estadísticas son solo de la OMIL.
    expect((await api(empresa(), 'GET', '/admin/estadisticas')).status).toBe(403);
  });
});
