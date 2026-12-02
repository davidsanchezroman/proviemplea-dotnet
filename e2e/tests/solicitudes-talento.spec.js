// Solicitudes de información de talentos (PB_12, RF_05) contra el stack real: la empresa aprobada
// pide información de un CV ciego, la solicitud queda en "Pendiente OMIL" sin datos personales y
// solo tras la autorización de la OMIL la empresa obtiene el contacto. Usa un vecino @e2e.invalid
// (prefijo de RUN 3) que se rechaza al terminar; la solicitud se cierra con motivo.
// Las pruebas dependen entre sí: ejecutar el archivo completo, no una sola con --grep.
import { test, expect } from '@playwright/test';
import { api, loginApi, PATRONES_PII, registrarVecinoE2E, tokenDe } from '../soporte.js';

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
      carreraOcupacion: carrera, nivelEducacional: 'Técnica', anosExperiencia: 2, competencias: ['Excel'], idiomas: [],
    });
    expect(perfil.status).toBe(201);
    codigo = perfil.body.codigoTalento;
    expect((await api(admin(), 'PATCH', `/admin/vecinos/${vecino.id}/estado`, { estado: 'Aprobada' })).status).toBe(200);
  });

  test.afterAll(async () => {
    // Limpieza aunque una prueba falle a medias: cierra la solicitud si sigue en proceso y rechaza al vecino.
    if (solicitudId) {
      const detalle = await api(admin(), 'GET', `/admin/solicitudes-talento/${solicitudId}`);
      if (detalle.body?.solicitud?.procesoActivo) {
        const r = await api(admin(), 'PATCH', `/admin/solicitudes-talento/${solicitudId}/etapa`, { estado: 'Cerrada', motivo: MOTIVO_CIERRE });
        if (r.status !== 200) console.warn(`Limpieza E2E: no se pudo cerrar la solicitud ${solicitudId} (HTTP ${r.status})`);
      }
    }
    if (vecino) {
      const r = await api(admin(), 'PATCH', `/admin/vecinos/${vecino.id}/estado`, { estado: 'Rechazada', motivo: MOTIVO_LIMPIEZA });
      if (r.status !== 200) console.warn(`Limpieza E2E: no se pudo rechazar al vecino ${vecino.id} (HTTP ${r.status})`);
    }
  });

  test('E2E-42 la empresa solicita información de un talento y queda Pendiente OMIL sin datos personales', async () => {
    // Lotes inválidos: vacío o con el mismo código repetido.
    expect((await api(empresa(), 'POST', RUTA, { codigosTalento: [] })).status).toBe(400);
    expect((await api(empresa(), 'POST', RUTA, { codigosTalento: [codigo, ` ${codigo} `] })).status).toBe(400);
    // Solo una empresa puede solicitar.
    expect((await api(tokenVecino, 'POST', RUTA, { codigosTalento: [codigo] })).status).toBe(403);

    const creada = await api(empresa(), 'POST', RUTA, { codigosTalento: [codigo] });
    solicitudId = creada.body?.[0]?.id;   // antes de las aserciones: la limpieza lo necesita
    expect(creada.status).toBe(201);
    expect(creada.body).toHaveLength(1);
    expect(creada.body[0]).toMatchObject({ codigoTalento: codigo, estado: 'Pendiente OMIL', procesoActivo: true });
    // Sin las fechas: un timestamp con offset podría parecer un RUN para PATRONES_PII.
    const texto = JSON.stringify(creada.body.map(({ fechaSolicitudUtc, ...resto }) => resto));
    expect(texto).not.toContain(vecino.email);
    expect(texto).not.toContain('Vecino Prueba E2E');
    for (const patron of Object.values(PATRONES_PII)) expect(texto).not.toMatch(patron);

    // Mientras el proceso sigue activo no se repite.
    expect((await api(empresa(), 'POST', RUTA, { codigosTalento: [codigo] })).status).toBe(409);
    // Sin autorización de la OMIL no hay contacto.
    expect((await api(empresa(), 'GET', `${RUTA}/${solicitudId}/contacto`)).status).toBe(403);
  });

  test('E2E-43 la OMIL autoriza la solicitud y la empresa obtiene el contacto del vecino', async () => {
    expect(solicitudId, 'E2E-43 depende de la solicitud creada en E2E-42').toBeDefined();
    // La empresa no puede autorizarse a sí misma.
    expect((await api(empresa(), 'PATCH', `/admin/solicitudes-talento/${solicitudId}/autorizar`)).status).toBe(403);

    const autorizada = await api(admin(), 'PATCH', `/admin/solicitudes-talento/${solicitudId}/autorizar`);
    expect(autorizada.status).toBe(200);
    expect(autorizada.body).toMatchObject({ id: solicitudId, codigoTalento: codigo, estado: 'Autorizada', procesoActivo: true });
    expect((await api(admin(), 'PATCH', `/admin/solicitudes-talento/${solicitudId}/autorizar`)).status).toBe(409);

    const contacto = await api(empresa(), 'GET', `${RUTA}/${solicitudId}/contacto`);
    expect(contacto.status).toBe(200);
    expect(contacto.body).toMatchObject({ codigoTalento: codigo, nombreCompleto: 'Vecino Prueba E2E', email: vecino.email });

    const detalle = await api(admin(), 'GET', `/admin/solicitudes-talento/${solicitudId}`);
    expect(detalle.body.historial.map((h) => h.estadoNuevo)).toEqual(['Pendiente OMIL', 'Autorizada']);
  });
});
