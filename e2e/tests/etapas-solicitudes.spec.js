// Seguimiento de solicitudes de talento (PB_16, RF_08): la OMIL mueve las etapas hasta la
// contratación, el talento sale de la vitrina y puede volver a publicarse; la OMIL consulta el
// historial y las estadísticas. Se ejecuta en serie sobre un vecino @e2e.invalid que se
// rechaza al terminar. Deja una contratación ficticia en la BD local (cuenta en las métricas).
// Las pruebas dependen entre sí: ejecutar el archivo completo, no una sola con --grep.
import { test, expect } from '@playwright/test';
import { api, loginApi, PATRONES_PII, registrarVecinoE2E, tokenDe } from '../soporte.js';

// Inician sesión con un vecino nuevo: loginApi espera 61 s si choca con el límite de logins.
const CON_LOGIN = 150_000;
const MOTIVO_LIMPIEZA = 'Vecino de prueba E2E, se rechaza al terminar.';
const MOTIVO_CIERRE = 'La empresa cerró el proceso de prueba E2E.';

test.describe.serial('Etapas de solicitudes de talento', () => {
  let vecino;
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
  const etapa = (id, estado, motivo) =>
    api(admin(), 'PATCH', `/admin/solicitudes-talento/${id}/etapa`, motivo ? { estado, motivo } : { estado });

  test.beforeAll(async () => {
    test.setTimeout(CON_LOGIN);
    vecino = await registrarVecinoE2E('6');
    // DetectorPii rechaza dígitos y palabras del nombre ("Vecino Prueba E2E"): la carrera usa letras.
    carrera = `Ocupacion etapas ${[...vecino.sufijo].map((d) => 'abcdefghij'[d]).join('')}`;
    ({ token: tokenVecino } = await loginApi(vecino.email, vecino.password));
    const perfil = await api(tokenVecino, 'PUT', '/vecinos/me/perfil', {
      carreraOcupacion: carrera, nivelEducacional: 'Técnica', anosExperiencia: 3, competencias: ['SQL'], idiomas: [],
    });
    expect(perfil.status).toBe(201);
    codigo = perfil.body.codigoTalento;
    expect((await api(admin(), 'PATCH', `/admin/vecinos/${vecino.id}/estado`, { estado: 'Aprobada' })).status).toBe(200);
  });

  test.afterAll(async () => {
    // Limpieza aunque una prueba falle a medias: cierra toda solicitud que siga en proceso
    // (Pendiente OMIL, Autorizada o Entrevista) y rechaza la cuenta de prueba.
    for (const id of [contratada, segunda].filter(Boolean)) {
      const detalle = await api(admin(), 'GET', `/admin/solicitudes-talento/${id}`);
      if (detalle.body?.solicitud?.procesoActivo) {
        expect((await etapa(id, 'Cerrada', MOTIVO_CIERRE)).status).toBe(200);
      }
    }
    if (vecino) {
      const r = await api(admin(), 'PATCH', `/admin/vecinos/${vecino.id}/estado`, { estado: 'Rechazada', motivo: MOTIVO_LIMPIEZA });
      expect(r.status).toBe(200);
    }
  });

  test('E2E-34 la OMIL lleva una solicitud hasta Contratado y el talento sale de la vitrina', async () => {
    expect(await enVitrina()).toBe(1);
    contratada = await solicitar();
    expect((await api(admin(), 'PATCH', `/admin/solicitudes-talento/${contratada}/autorizar`)).status).toBe(200);

    const cv = () => api(empresa(), 'GET', `/empresas/me/solicitudes-talento/${contratada}/cv-ciego`);
    expect((await cv()).status).toBe(200);
    // Desde la entrevista la intermediación la lleva la OMIL: la empresa ya no consulta el CV.
    expect((await etapa(contratada, 'Entrevista')).status).toBe(200);
    expect((await cv()).status).toBe(403);

    const contratacion = await etapa(contratada, 'Contratado');
    expect(contratacion.status).toBe(200);
    expect(contratacion.body.procesoActivo).toBe(false);
    expect(await enVitrina()).toBe(0);
    // Terminado el proceso, la empresa tampoco ve el CV ciego.
    expect((await cv()).status).toBe(403);
    // Un talento contratado no puede volver a solicitarse.
    expect((await api(empresa(), 'POST', '/empresas/me/solicitudes-talento', { codigosTalento: [codigo] })).status).toBe(400);
  });

  test('E2E-35 el vecino vuelve a publicarse y una nueva solicitud se cierra con motivo', async () => {
    const perfil = await api(tokenVecino, 'GET', '/vecinos/me/perfil');
    expect(perfil.body.disponible).toBe(false);
    expect((await api(tokenVecino, 'PATCH', '/vecinos/me/perfil/disponibilidad', { disponible: false })).status).toBe(400);

    const disponible = await api(tokenVecino, 'PATCH', '/vecinos/me/perfil/disponibilidad', { disponible: true });
    expect(disponible.status).toBe(200);
    expect(await enVitrina()).toBe(1);

    segunda = await solicitar();
    expect((await etapa(segunda, 'Cerrada')).status).toBe(400);   // cerrar exige motivo
    expect((await etapa(segunda, 'Entrevista')).status).toBe(409); // pendiente: falta autorizar
    expect((await etapa(segunda, 'Cerrada', MOTIVO_CIERRE)).status).toBe(200);
  });

  test('E2E-36 la OMIL consulta el historial y las estadísticas sin datos personales', async () => {
    const detalle = await api(admin(), 'GET', `/admin/solicitudes-talento/${contratada}`);
    expect(detalle.status).toBe(200);
    expect(detalle.body.solicitud.estado).toBe('Contratado');
    expect(detalle.body.solicitud.codigoTalento).toBe(codigo);
    expect(detalle.body.historial.map((h) => h.estadoNuevo))
      .toEqual(['Pendiente OMIL', 'Autorizada', 'Entrevista', 'Contratado']);
    const texto = JSON.stringify(detalle.body);
    expect(texto).not.toContain('Vecino Prueba E2E');
    for (const patron of Object.values(PATRONES_PII)) expect(texto).not.toMatch(patron);

    // El listado va de la más antigua a la más reciente: la recién contratada está en la última página.
    const ruta = '/admin/solicitudes-talento?estado=Contratado&tamanoPagina=50';
    const primera = await api(admin(), 'GET', ruta);
    expect(primera.status).toBe(200);
    const ultima = await api(admin(), 'GET', `${ruta}&pagina=${primera.body.totalPaginas}`);
    expect(ultima.body.resultados.some((s) => s.id === contratada)).toBe(true);
    expect(ultima.body.resultados.every((s) => s.estado === 'Contratado')).toBe(true);

    const stats = await api(admin(), 'GET', '/admin/estadisticas');
    expect(stats.status).toBe(200);
    expect(Object.keys(stats.body.solicitudesPorEstado))
      .toEqual(['Pendiente OMIL', 'Autorizada', 'Entrevista', 'Contratado', 'No seleccionado', 'Cerrada']);
    expect(stats.body.contratados).toBeGreaterThanOrEqual(1);
    expect(stats.body.solicitudesPorEstado.Contratado).toBe(stats.body.contratados);
    // Las estadísticas son solo de la OMIL.
    expect((await api(empresa(), 'GET', '/admin/estadisticas')).status).toBe(403);
  });
});
