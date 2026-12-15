// Registro y cuenta corporativa (PB_10, RF_03) contra el stack real: correo corporativo,
// validación de la OMIL antes de buscar en la vitrina y reclutadores de la misma empresa.
// La empresa de prueba usa un dominio .invalid y al terminar la OMIL la rechaza, lo que deja
// también a sus usuarios en estado Rechazada.
// RUN y RUT de 8 dígitos (prefijo + sufijo de 7; uno de 9 no es válido y daría 400).
// Prefijos usados aquí: 9 (representante), 7 (RUT de empresa), 8, 4, 5, 6, 3 y 2 (reclutadores).
import { test, expect } from '@playwright/test';
import { API, api, estadoAlmacenado, FRONT, loginApi, runValido, tokenDe } from '../soporte.js';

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

    admin.sesion = await loginApi(admin.email, CLAVE);
    admin.token = admin.sesion.token;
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
    // El reclutador no administra la cuenta: no agrega usuarios ni ve la lista del equipo (T-02).
    expect((await api(token, 'POST', '/empresas/me/usuarios', datos(`otro@${dominio}`, `5${sufijo}`))).status).toBe(403);
    expect((await api(token, 'GET', '/empresas/me/usuarios')).status).toBe(403);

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

  test('E2E-53 el administrador gestiona su equipo desde la pantalla Equipo', async ({ browser }) => {
    expect(admin.sesion, 'E2E-53 depende de la empresa aprobada en E2E-40').toBeDefined();
    const email = `equipo@${dominio}`;
    const contexto = await browser.newContext({ storageState: estadoAlmacenado(admin.sesion) });
    const page = await contexto.newPage();
    await page.goto(`${FRONT}/empresa/perfil`);
    await page.getByRole('link', { name: 'Gestionar equipo' }).click();
    await expect(page.getByRole('heading', { name: 'Equipo', level: 1 })).toBeVisible();

    // La API valida el dominio y el error se muestra junto al campo.
    await page.getByLabel('RUN').fill(runValido(`6${sufijo}`));
    await page.getByLabel('Nombre completo').fill('Analista Equipo');
    await page.getByLabel('Correo corporativo').fill(`equipo.${sufijo}@otrodominio.invalid`);
    await page.getByLabel(/Contraseña inicial/).fill(CLAVE);
    await page.getByRole('checkbox', { name: /aceptó expresamente/ }).check();
    await page.getByRole('button', { name: 'Agregar reclutador' }).click();
    await expect(page.locator('#reclutador-email-error')).toBeVisible();

    await page.getByLabel('Correo corporativo').fill(email);
    await page.getByRole('button', { name: 'Agregar reclutador' }).click();
    await expect(page.getByRole('status')).toContainText('Analista Equipo ya puede ingresar');
    const fila = page.getByRole('row').filter({ hasText: email });
    await expect(fila).toContainText('Reclutador');
    await expect(fila).toContainText('Activo');

    // Desactivar pide confirmación en la página.
    await fila.getByRole('button', { name: 'Desactivar a Analista Equipo' }).click();
    await fila.getByRole('button', { name: 'Confirmar desactivación' }).click();
    await expect(fila).toContainText('Desactivado');
    // Al administrador no se le ofrece desactivarse.
    await expect(page.getByRole('row').filter({ hasText: admin.email }).getByRole('button')).toHaveCount(0);
    await contexto.close();

    const miembro = (await api(admin.token, 'GET', '/empresas/me/usuarios')).body.find((m) => m.email === email);
    expect(miembro.activo).toBe(false);
  });

  // T-01: el administrador edita reseña, modalidad y logo; el reclutador ve el perfil en solo lectura.
  test('E2E-62 el administrador edita reseña, modalidad y logo; el reclutador solo lee', async ({ browser }) => {
    test.setTimeout(CON_LOGIN);
    expect(admin.sesion, 'E2E-62 depende de la empresa aprobada en E2E-40').toBeDefined();
    const contexto = await browser.newContext({ storageState: estadoAlmacenado(admin.sesion) });
    const page = await contexto.newPage();
    await page.goto(`${FRONT}/empresa/perfil`);

    // La tarjeta lista al equipo; las acciones siguen en la pantalla Equipo.
    const { body: equipo } = await api(admin.token, 'GET', '/empresas/me/usuarios');
    const lista = page.getByRole('list', { name: 'Usuarios de la empresa' });
    await expect(lista.getByRole('listitem')).toHaveCount(equipo.length);
    for (const miembro of equipo) await expect(lista).toContainText(miembro.email);

    // PNG de 1x1 real: la API valida la firma del archivo.
    const png = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==', 'base64');
    await page.getByLabel(/Logo de la empresa/).setInputFiles({ name: 'logo.png', mimeType: 'image/png', buffer: png });
    await expect(page.getByRole('img', { name: /Logo de Comercial Prueba/ })).toBeVisible();

    await page.getByRole('button', { name: 'Editar' }).click();
    await page.getByLabel('Modalidad de contratación').selectOption('Outsourcing');
    await page.getByLabel('Teléfono de contacto').fill('+56 9 8765 4321');
    await page.getByLabel('Reseña de la empresa').fill('Comercio minorista con foco en atención al cliente.');
    await page.getByRole('button', { name: 'Guardar' }).click();
    await expect(page.getByText('Perfil actualizado correctamente.')).toBeVisible();
    await expect(page.getByText('Comercio minorista con foco en atención al cliente.')).toBeVisible();
    await expect(page.getByText('+56 9 8765 4321')).toBeVisible();
    await contexto.close();

    const email = `lectura@${dominio}`;
    const alta = await api(admin.token, 'POST', '/empresas/me/usuarios',
      { run: runValido(`3${sufijo}`), nombreCompleto: 'Analista Lectura', email, password: CLAVE, aceptaTratamientoDatos: true });
    expect(alta.status).toBe(201);
    const lectura = await browser.newContext({ storageState: estadoAlmacenado(await loginApi(email, CLAVE)) });
    const vista = await lectura.newPage();
    await vista.goto(`${FRONT}/empresa/perfil`);
    await expect(vista.getByRole('note')).toContainText('Solo el administrador');
    await expect(vista.getByText('Outsourcing')).toBeVisible();
    await expect(vista.getByText('Teléfono de contacto')).toHaveCount(0);   // dato del representante
    await expect(vista.getByRole('button', { name: 'Editar' })).toHaveCount(0);
    await expect(vista.getByLabel(/Logo de la empresa/)).toHaveCount(0);
    await expect(vista.getByRole('list', { name: 'Usuarios de la empresa' })).toHaveCount(0);
    await lectura.close();
  });

  // T-02: el administrador cambia roles desde Equipo; el reclutador no ve la pantalla.
  test('E2E-63 el administrador cambia roles y el reclutador no accede a Equipo', async ({ browser }) => {
    test.setTimeout(CON_LOGIN);
    expect(admin.sesion, 'E2E-63 depende de la empresa aprobada en E2E-40').toBeDefined();
    const email = `roles@${dominio}`;
    const alta = await api(admin.token, 'POST', '/empresas/me/usuarios',
      { run: runValido(`2${sufijo}`), nombreCompleto: 'Analista Roles', email, password: CLAVE, aceptaTratamientoDatos: true });
    expect(alta.status).toBe(201);

    const contexto = await browser.newContext({ storageState: estadoAlmacenado(admin.sesion) });
    const page = await contexto.newPage();
    await page.goto(`${FRONT}/empresa/equipo`);
    await page.getByLabel('Rol de Analista Roles').selectOption('Administrador');
    await expect(page.getByRole('status')).toContainText('Analista Roles ahora es Administrador');
    await page.getByLabel('Rol de Analista Roles').selectOption('Reclutador');
    await expect(page.getByRole('status')).toContainText('Analista Roles ahora es Reclutador');
    await contexto.close();

    const reclutador = await browser.newContext({ storageState: estadoAlmacenado(await loginApi(email, CLAVE)) });
    const vista = await reclutador.newPage();
    await vista.goto(`${FRONT}/empresa/equipo`);
    await expect(vista.getByRole('note')).toContainText('Solo el administrador');
    await expect(vista.getByRole('table')).toHaveCount(0);
    await expect(vista.getByRole('link', { name: 'Equipo' })).toHaveCount(0);
    await reclutador.close();
  });
});
