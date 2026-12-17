// Entrega del contacto del talento a la empresa derivada (V27), por la interfaz de los tres roles.
// Regla de la OMIL (17/12): sin la autorización del talento el caso no se deriva, y derivar entrega el contacto.
// En serie sobre un vecino @e2e.invalid que se rechaza al terminar.
import { test, expect } from '@playwright/test';
import { API, api, estadoAlmacenado, FRONT, loginApi, PDF_MINIMO, registrarVecinoE2E, runValido, sesion, tokenDe } from '../soporte.js';

const CON_LOGIN = 150_000;
const MOTIVO = 'Cierre del caso de prueba E2E.';

test.describe.serial('Contacto del talento a la empresa', () => {
  let vecino;
  let sesionVecino;
  let codigo;
  let id;

  const admin = () => tokenDe('admin');
  const empresa = () => tokenDe('empresa');
  const contacto = () => api(empresa(), 'GET', `/empresa/intermediaciones/${id}/contacto`);

  // Página con la sesión de un rol; un fallo no deja abierto el contexto.
  const conPagina = async (browser, storageState, viewport, accion) => {
    const contexto = await browser.newContext({ storageState, viewport });
    try {
      const page = await contexto.newPage();
      page.on('dialog', (d) => d.accept());
      await accion(page);
    } finally {
      await contexto.close();
    }
  };
  const ESCRITORIO = { width: 1280, height: 900 };
  const MOVIL = { width: 390, height: 844 };
  const sinDesborde = async (page) =>
    expect(await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth)).toBeLessThanOrEqual(0);

  test.beforeAll(async () => {
    test.setTimeout(CON_LOGIN);
    vecino = await registrarVecinoE2E('7');
    sesionVecino = await loginApi(vecino.email, vecino.password);
    const perfil = await api(sesionVecino.token, 'PUT', '/vecinos/me/perfil', {
      carreraOcupacion: 'Ocupacion contacto', nivelEducacional: 'Técnica', anosExperiencia: 3, competencias: ['SQL'], idiomas: [],
    });
    expect(perfil.status).toBe(201);
    codigo = perfil.body.codigoTalento;
    expect((await api(admin(), 'PATCH', `/admin/vecinos/${vecino.id}/estado`, { estado: 'Aprobada' })).status).toBe(200);
    const creada = await api(empresa(), 'POST', '/empresa/intermediaciones', { solicitudes: [{ codigoTalento: codigo }] });
    expect(creada.status).toBe(201);
    id = creada.body[0].id;
    expect((await api(admin(), 'PATCH', `/omil/intermediaciones/${id}/estado`, { estado: 'EnGestion', observacion: 'Gestión E2E.' })).status).toBe(200);
  });

  test.afterAll(async () => {
    if (id) await api(admin(), 'PATCH', `/omil/intermediaciones/${id}/estado`, { estado: 'CerradoSinColocacion', observacion: 'Limpieza E2E.', motivoCierre: MOTIVO });
    if (vecino) await api(admin(), 'PATCH', `/admin/vecinos/${vecino.id}/estado`, { estado: 'Rechazada', motivo: MOTIVO });
  });

  const abrirPanel = async (page) => {
    await page.goto(`${FRONT}/admin/solicitudes`);
    await page.getByPlaceholder(/Buscar código/).fill(codigo);
    await page.locator('article').filter({ hasText: codigo }).getByRole('button', { name: 'Gestionar caso' }).click();
    return page.getByRole('dialog');
  };

  const abrirCaso = async (page) => {
    const panel = await abrirPanel(page);
    await panel.getByLabel('Nuevo estado').selectOption('DerivadoEmpresa');
    return panel;
  };

  test('E2E-85 sin autorización del talento la OMIL no puede derivar el caso', async ({ browser }) => {
    await conPagina(browser, sesion('admin'), ESCRITORIO, async (page) => {
      const panel = await abrirCaso(page);
      await expect(panel.getByText('El talento no ha autorizado compartir su contacto')).toBeVisible();
      await expect(panel.getByText('Sin su contacto no se puede derivar el caso')).toBeVisible();
      await panel.getByLabel('Observación obligatoria').fill('Se intenta derivar sin contacto.');
      await expect(panel.getByRole('button', { name: 'Guardar estado' })).toBeDisabled();
    });
    const derivar = await api(admin(), 'PATCH', `/omil/intermediaciones/${id}/estado`, { estado: 'DerivadoEmpresa', observacion: 'Intento por API.' });
    expect(derivar.status).toBe(409);
  });

  test('E2E-92 el talento ve que una empresa espera su contacto y lo autoriza desde el aviso', async ({ browser }) => {
    for (const viewport of [ESCRITORIO, MOVIL]) {
      await conPagina(browser, estadoAlmacenado(sesionVecino), viewport, async (page) => {
        await page.goto(`${FRONT}/talento/mensajes`);
        await expect(page.getByText('Una empresa está interesada en tu perfil').first()).toBeVisible();
        await page.goto(`${FRONT}/talento/solicitudes`);
        await expect(page.getByRole('status').filter({ hasText: 'Una empresa está interesada en tu perfil' })).toBeVisible();
        await sinDesborde(page);
        if (process.env.CAPTURAS) await page.screenshot({ path: `${process.env.CAPTURAS}/aviso-${viewport.width}.png` });
      });
    }
    await conPagina(browser, estadoAlmacenado(sesionVecino), MOVIL, async (page) => {
      await page.goto(`${FRONT}/talento/solicitudes`);
      await page.getByRole('link', { name: /Autorizar en Privacidad y mis datos/ }).click();
      await page.getByRole('button', { name: 'Aceptar compartir mi contacto' }).click();
      await expect(page.getByRole('button', { name: 'Revocar compartir mi contacto' })).toBeVisible();
      await expect(page.getByText('Contacto con empresas — Aceptado')).toBeVisible();
      await page.goto(`${FRONT}/talento/solicitudes`);
      await expect(page.getByRole('heading', { name: 'Mis procesos' })).toBeVisible();
      await expect(page.getByRole('status').filter({ hasText: 'Una empresa está interesada' })).toHaveCount(0);
    });
  });

  test('E2E-86 al derivar la OMIL entrega el contacto, la empresa lo ve y el talento recibe el aviso', async ({ browser }) => {
    expect((await contacto()).status).toBe(403);
    await conPagina(browser, sesion('admin'), ESCRITORIO, async (page) => {
      const panel = await abrirCaso(page);
      await expect(panel.getByRole('checkbox', { name: /Compartir los datos de contacto/ })).toHaveCount(0);
      await expect(panel.getByRole('list', { name: 'Datos que verá la empresa' })).toContainText(vecino.email);
      await panel.getByLabel('Observación obligatoria').fill('Se deriva a la empresa con contacto.');
      await panel.getByRole('button', { name: 'Guardar estado' }).scrollIntoViewIfNeeded();
      if (process.env.CAPTURAS) await page.screenshot({ path: `${process.env.CAPTURAS}/omil.png` });
      await panel.getByRole('button', { name: 'Guardar estado' }).click();
      await expect(panel.getByText('Contacto del talento compartido con la empresa por')).toBeVisible();
    });
    for (const viewport of [ESCRITORIO, MOVIL]) {
      await conPagina(browser, sesion('empresa'), viewport, async (page) => {
        await page.goto(`${FRONT}/empresa/seguimiento`);
        const ficha = page.getByRole('region', { name: `Contacto de ${codigo}` });
        await expect(page.getByText(vecino.email)).toHaveCount(0);
        await ficha.getByRole('button', { name: 'Ver datos de contacto' }).click();
        await expect(ficha).toContainText('Vecino Prueba E2E');
        await expect(ficha).toContainText(vecino.email);
        await expect(ficha).toContainText('Teléfono: no informado');
        await sinDesborde(page);
        if (process.env.CAPTURAS) await page.screenshot({ path: `${process.env.CAPTURAS}/empresa-${viewport.width}.png` });
      });
    }
    await conPagina(browser, estadoAlmacenado(sesionVecino), ESCRITORIO, async (page) => {
      await page.goto(`${FRONT}/talento/mensajes`);
      await expect(page.getByText('Compartimos tu contacto con una empresa').first()).toBeVisible();
    });
  });

  test('E2E-87 al retirar la autorización la empresa deja de ver el contacto', async ({ browser }) => {
    expect((await contacto()).status).toBe(200);
    await conPagina(browser, estadoAlmacenado(sesionVecino), ESCRITORIO, async (page) => {
      await page.goto(`${FRONT}/cuenta/privacidad`);
      await page.getByRole('button', { name: 'Revocar compartir mi contacto' }).click();
      await expect(page.getByText('Las empresas ya no pueden ver tu contacto')).toBeVisible();
    });
    expect((await contacto()).status).toBe(403);
    await conPagina(browser, sesion('empresa'), ESCRITORIO, async (page) => {
      await page.goto(`${FRONT}/empresa/seguimiento`);
      await expect(page.getByText(codigo).first()).toBeVisible();
      await expect(page.getByRole('region', { name: `Contacto de ${codigo}` })).toHaveCount(0);
    });
  });

  test('E2E-88 si el talento vuelve a autorizar, la OMIL comparte otra vez el contacto desde el caso', async ({ browser }) => {
    expect((await api(sesionVecino.token, 'PUT', '/consentimientos/me/contacto-empresas', { acepta: true })).status).toBe(200);
    expect((await contacto()).status).toBe(403);   // volver a autorizar no basta: la OMIL comparte otra vez
    await conPagina(browser, sesion('admin'), ESCRITORIO, async (page) => {
      const panel = await abrirPanel(page);
      const boton = panel.getByRole('button', { name: 'Compartir contacto' });
      await boton.scrollIntoViewIfNeeded();
      if (process.env.CAPTURAS) await page.screenshot({ path: `${process.env.CAPTURAS}/despues.png` });
      await boton.click();
      await expect(panel.getByText('Contacto del talento compartido con la empresa por')).toBeVisible();
      await expect(boton).toHaveCount(0);
    });
    expect((await contacto()).status).toBe(200);
  });

  test('E2E-89 la OMIL registra en la ficha la autorización firmada de quien no tiene clave propia', async ({ browser }) => {
    const comunas = (await api(admin(), 'GET', '/comunas')).body;
    const form = new FormData();
    const datos = {
      Run: runValido(`8${vecino.sufijo}`), NombreCompleto: 'Persona Presencial', Telefono: '+56 9 1234 5678',
      ComunaId: String(comunas.find((c) => /providencia/i.test(c.nombre)).id), AceptaTratamientoDatos: 'true', RespaldoConsentimiento: 'Folio E2E 1',
    };
    for (const [campo, valor] of Object.entries(datos)) form.append(campo, valor);
    form.append('Comprobante', new Blob([PDF_MINIMO], { type: 'application/pdf' }), 'comprobante.pdf');
    const alta = await fetch(`${API}/admin/vecinos`, { method: 'POST', headers: { Authorization: `Bearer ${admin()}` }, body: form });
    expect(alta.status).toBe(201);
    const { id: personaId } = await alta.json();
    try {
      await conPagina(browser, sesion('admin'), MOVIL, async (page) => {
        await page.goto(`${FRONT}/admin/talentos/${personaId}`);
        const seccion = page.getByRole('region', { name: 'Compartir contacto con empresas' });
        await seccion.getByLabel('Dónde quedó el documento firmado').fill('Folio E2E 2');
        await seccion.getByRole('checkbox').check();
        if (process.env.CAPTURAS) await seccion.screenshot({ path: `${process.env.CAPTURAS}/ficha.png` });
        await seccion.getByRole('button', { name: 'Registrar autorización' }).click();
        await expect(seccion).toContainText('Autorización vigente');
        await expect(seccion.getByRole('button', { name: 'Registrar retiro' })).toBeVisible();
        await sinDesborde(page);
      });
      // Quien tiene clave propia decide en su cuenta: la ficha no ofrece el registro.
      await conPagina(browser, sesion('admin'), ESCRITORIO, async (page) => {
        await page.goto(`${FRONT}/admin/talentos/${vecino.id}`);
        const seccion = page.getByRole('region', { name: 'Compartir contacto con empresas' });
        await expect(seccion).toContainText('tiene su propia clave');
        await expect(seccion.getByRole('button')).toHaveCount(0);
      });
    } finally {
      await api(admin(), 'PATCH', `/admin/vecinos/${personaId}/estado`, { estado: 'Rechazada', motivo: MOTIVO });
    }
  });
});
