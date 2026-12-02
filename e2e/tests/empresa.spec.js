// Registro y cuenta corporativa (PB_10, RF_03) contra el stack real: correo corporativo,
// validación de la OMIL antes de buscar en la vitrina y reclutadores de la misma empresa.
// La empresa de prueba usa un dominio .invalid y al terminar la OMIL la rechaza, lo que deja
// también a sus usuarios en estado Rechazada.
// RUN y RUT de 8 dígitos (prefijo + sufijo de 7; uno de 9 no es válido y daría 400).
// Prefijos usados aquí: 9 (representante), 7 (RUT de empresa), 8, 4 y 5 (reclutadores).
import { test, expect } from '@playwright/test';
import { API, api, loginApi, runValido, tokenDe } from '../soporte.js';

const CON_LOGIN = 150_000;   // loginApi espera 61 s si choca con el límite de 10 logins/min
const MOTIVO_LIMPIEZA = 'Empresa de prueba E2E, se rechaza al terminar.';
const CLAVE = 'ClaveE2E2026!';

test.describe.serial('Cuenta de empresa', () => {
  const sufijo = Date.now().toString().slice(-7);
  const dominio = `empresa${sufijo}.invalid`;
  const admin = { email: `rrhh@${dominio}` };
  const reclutador = { email: `seleccion@${dominio}` };
  let empresaId;

  const registro = async (email) => {
    const [rubros, comunas] = await Promise.all([
      fetch(`${API}/rubros`).then((r) => r.json()),
      fetch(`${API}/comunas`).then((r) => r.json()),
    ]);
    const r = await fetch(`${API}/empresas/registro`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        run: runValido(`9${sufijo}`), nombreCompleto: 'Encargada Seleccion', email, password: CLAVE,
        rutEmpresa: runValido(`7${sufijo}`), razonSocial: `Comercial Prueba ${sufijo} SpA`,
        sectorIndustrialId: rubros[0].id, comunaId: comunas.find((c) => /providencia/i.test(c.nombre)).id,
        tipoEmpresa: 'Pequeña', aceptaTratamientoDatos: true,
      }),
    });
    return { status: r.status, body: await r.json().catch(() => null) };
  };

  test.afterAll(async () => {
    if (empresaId) {
      const r = await api(tokenDe('admin'), 'PATCH', `/admin/empresas/${empresaId}/estado`, { estado: 'Rechazada', motivo: MOTIVO_LIMPIEZA });
      if (r.status !== 200) console.warn(`Limpieza E2E: no se pudo rechazar la empresa ${empresaId} (HTTP ${r.status})`);
    }
  });

  test('E2E-40 la empresa se registra con correo corporativo y busca talentos solo tras la aprobación de la OMIL', async () => {
    test.setTimeout(CON_LOGIN);
    // Un correo gratuito no acredita a la organización.
    const gratuito = await registro(`rrhh.${sufijo}@gmail.com`);
    expect(gratuito.status).toBe(400);
    expect(Object.keys(gratuito.body.errors)).toContain('Email');

    const creada = await registro(admin.email);
    empresaId = creada.body?.empresaId;   // antes de las aserciones: la limpieza la necesita
    expect(creada.status, JSON.stringify(creada.body)).toBe(201);
    expect(creada.body.estadoValidacion).toBe('Pendiente');
    expect((await registro(admin.email)).status).toBe(409);   // mismo RUT de empresa y correo

    ({ token: admin.token } = await loginApi(admin.email, CLAVE));
    expect((await api(admin.token, 'GET', '/talentos')).status).toBe(403);   // pendiente: aún no busca

    const aprobada = await api(tokenDe('admin'), 'PATCH', `/admin/empresas/${empresaId}/estado`, { estado: 'Aprobada' });
    expect(aprobada.status).toBe(200);
    // El mismo token sirve: la aprobación se revisa en la BD, no en el token.
    const vitrina = await api(admin.token, 'GET', '/talentos');
    expect(vitrina.status).toBe(200);
    expect(vitrina.body).toHaveProperty('resultados');

    const perfil = await api(admin.token, 'GET', '/empresas/me');
    expect(perfil.status).toBe(200);
    expect(perfil.body.razonSocial).toBe(`Comercial Prueba ${sufijo} SpA`);
  });

  test('E2E-41 el administrador agrega un reclutador del mismo dominio que busca talentos y luego lo desactiva', async () => {
    test.setTimeout(CON_LOGIN);
    expect(admin.token, 'E2E-41 depende de la empresa aprobada en E2E-40').toBeDefined();
    const datos = (email, run) => ({ run: runValido(run), nombreCompleto: 'Analista Seleccion', email, password: CLAVE, aceptaTratamientoDatos: true });

    // Otro dominio no pertenece a la empresa.
    const otroDominio = await api(admin.token, 'POST', '/empresas/me/usuarios', datos(`seleccion.${sufijo}@otrodominio.invalid`, `4${sufijo}`));
    expect(otroDominio.status).toBe(400);
    expect(Object.keys(otroDominio.body.errors)).toContain('Email');

    const alta = await api(admin.token, 'POST', '/empresas/me/usuarios', datos(reclutador.email, `8${sufijo}`));
    expect(alta.status).toBe(201);
    const { token } = await loginApi(reclutador.email, CLAVE);
    expect((await api(token, 'GET', '/talentos')).status).toBe(200);
    // El reclutador ve a su equipo, pero no administra la cuenta: no puede agregar usuarios.
    expect((await api(token, 'POST', '/empresas/me/usuarios', datos(`otro@${dominio}`, `5${sufijo}`))).status).toBe(403);

    const miembros = (await api(admin.token, 'GET', '/empresas/me/usuarios')).body;
    const miembro = miembros.find((m) => m.email === reclutador.email);
    expect(miembro, 'el reclutador debe aparecer entre los usuarios de la empresa').toBeDefined();
    const id = miembro.usuarioId;
    const baja = await api(admin.token, 'DELETE', `/empresas/me/usuarios/${id}`);
    expect(baja.status).toBe(200);
    expect(baja.body.activo).toBe(false);
    // Con la cuenta desactivada el login falla. Si choca con el límite de logins (429), espera y reintenta.
    const login = () => fetch(`${API}/auth/login`, {
      method: 'POST', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ email: reclutador.email, password: CLAVE }),
    });
    let r = await login();
    if (r.status === 429) {
      await new Promise((ok) => setTimeout(ok, 61_000));
      r = await login();
    }
    expect(r.status).toBe(401);
  });
});
