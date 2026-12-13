// Entrega del contacto del talento a la empresa derivada (V27), por la interfaz de los tres roles.
// En serie sobre un vecino @e2e.invalid que se rechaza al terminar.
import { test, expect } from '@playwright/test';
import { api, estadoAlmacenado, FRONT, loginApi, registrarVecinoE2E, sesion, tokenDe } from '../soporte.js';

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

  const abrirCaso = async (page) => {
    await page.goto(`${FRONT}/admin/solicitudes`);
    await page.getByPlaceholder(/Buscar código/).fill(codigo);
    await page.locator('article').filter({ hasText: codigo }).getByRole('button', { name: 'Gestionar caso' }).click();
    const panel = page.getByRole('dialog');
    await panel.getByLabel('Nuevo estado').selectOption('DerivadoEmpresa');
    return panel;
  };

  test('E2E-85 sin autorización la OMIL no puede compartir; el talento la activa en su cuenta', async ({ browser }) => {
    await conPagina(browser, sesion('admin'), ESCRITORIO, async (page) => {
      const panel = await abrirCaso(page);
      await expect(panel.getByText('El talento no ha autorizado compartir su contacto')).toBeVisible();
      await expect(panel.getByRole('checkbox', { name: /Compartir los datos de contacto/ })).toHaveCount(0);
    });
    await conPagina(browser, estadoAlmacenado(sesionVecino), MOVIL, async (page) => {
      await page.goto(`${FRONT}/cuenta/privacidad`);
      await page.getByRole('button', { name: 'Aceptar compartir mi contacto' }).click();
      await expect(page.getByRole('button', { name: 'Revocar compartir mi contacto' })).toBeVisible();
      await expect(page.getByText('Contacto con empresas — Aceptado')).toBeVisible();
      await sinDesborde(page);
    });
  });

  test('E2E-86 la OMIL deriva con el contacto, la empresa lo ve y el talento recibe el aviso', async ({ browser }) => {
    expect((await contacto()).status).toBe(403);
    await conPagina(browser, sesion('admin'), ESCRITORIO, async (page) => {
      const panel = await abrirCaso(page);
      await panel.getByRole('checkbox', { name: /Compartir los datos de contacto/ }).check();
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
});
