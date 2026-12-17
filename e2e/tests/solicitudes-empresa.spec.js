// Vitrina resumida y solicitudes desde la pantalla de la empresa (PB_11, PB_12, PB_14; acuerdo OMIL 26/11).
// E2E-46: el detalle por código muestra el perfil resumido, sin empleador ni descripción.
// E2E-47: la competencia elegida del catálogo completo llega como filtro a la API (T-03).
// E2E-48: la empresa solicita desde el detalle, la OMIL autoriza y la empresa abre el CV ciego completo
//         desde "Seguimiento"; nunca ve nombre, correo ni teléfono.
// E2E-66: la empresa escribe a la OMIL desde Seguimiento; la OMIL responde desde su detalle (sin
//         poder incluir el nombre del vecino) y la empresa ve el aviso de no leído (T-05).
// E2E-78: la OMIL ve en el caso el teléfono de contacto que la empresa edita en su perfil.
// E2E-64: con el caso derivado, la empresa registra la etapa, deja una nota interna y lo descarta
//         con motivo desde "Seguimiento" (T-04).
// E2E-57: cerrada la solicitud, sale de "Seguimiento" (solo procesos activos) y queda en "Historial".
// E2E-58: el panel de la empresa saluda con la razón social y el nombre del usuario, sin su correo
//         (independiente; usa la cuenta de demo EMPRESA_APROBADA).
// Usa un vecino @e2e.invalid (prefijo de RUN 7) que se rechaza al terminar; la solicitud se cierra con motivo.
// Las pruebas dependen entre sí: ejecutar el archivo completo, no una sola con --grep.
import { test, expect } from '@playwright/test';
import { api, EMPRESA_APROBADA, loginApi, PATRONES_PII, registrarVecinoE2E, sesion, tokenDe } from '../soporte.js';

const CON_LOGIN = 150_000;   // loginApi espera 61 s si choca con el límite de 10 logins/min
const MOTIVO_LIMPIEZA = 'Vecino de prueba E2E, se rechaza al terminar.';
const MOTIVO_CIERRE = 'Solicitud de prueba E2E, se cierra al terminar.';

test.use({ storageState: sesion('empresa') });

test.describe.serial('Vitrina resumida y solicitudes de la empresa', () => {
  let vecino;
  let codigo;
  let solicitudId;
  let publico;

  test.beforeAll(async () => {
    test.setTimeout(CON_LOGIN);
    vecino = await registrarVecinoE2E('7');
    // DetectorPii rechaza dígitos y palabras del nombre ("Vecino Prueba E2E"): textos con letras.
    const marca = [...vecino.sufijo].map((d) => 'abcdefghij'[d]).join('');
    publico = { empresa: `Comercial Oculta ${marca}`, descripcion: `Gestion de inventario ${marca}` };
    const { token } = await loginApi(vecino.email, vecino.password);
    // Regla OMIL (17/12): sin autorizar el contacto el caso no se deriva.
    expect((await api(token, 'PUT', '/consentimientos/me/contacto-empresas', { acepta: true })).status).toBe(200);
    const perfil = await api(token, 'PUT', '/vecinos/me/perfil', {
      carreraOcupacion: `Bodeguero ${marca}`, nivelEducacional: 'Media', anosExperiencia: 4,
      competencias: ['Inventario'], idiomas: [],
    });
    expect(perfil.status).toBe(201);
    codigo = perfil.body.codigoTalento;
    const experiencia = await api(token, 'POST', '/vecinos/me/perfil/experiencias', {
      cargo: 'Encargado de bodega', empresa: publico.empresa, descripcion: publico.descripcion,
      fechaInicio: '2020-02-03', actualmenteTrabajando: true,
    });
    expect(experiencia.status).toBe(201);
    expect((await api(tokenDe('admin'), 'PATCH', `/admin/vecinos/${vecino.id}/estado`, { estado: 'Aprobada' })).status).toBe(200);
  });

  test.afterAll(async () => {
    if (solicitudId) {
      const cierre = await api(tokenDe('admin'), 'PATCH', `/omil/intermediaciones/${solicitudId}/estado`, { estado: 'CerradoSinColocacion', observacion: 'Cierre E2E.', motivoCierre: MOTIVO_CIERRE });
      if (cierre.status !== 200) console.warn(`Limpieza E2E: no se pudo cerrar la solicitud ${solicitudId} (HTTP ${cierre.status})`);
    }
    if (vecino) {
      const r = await api(tokenDe('admin'), 'PATCH', `/admin/vecinos/${vecino.id}/estado`, { estado: 'Rechazada', motivo: MOTIVO_LIMPIEZA });
      if (r.status !== 200) console.warn(`Limpieza E2E: no se pudo rechazar al vecino ${vecino.id} (HTTP ${r.status})`);
    }
  });

  test('E2E-46 el detalle por código muestra el perfil resumido, sin empleador ni descripción', async ({ page }) => {
    const respuesta = page.waitForResponse((r) => r.url().includes(`/api/talentos/${codigo}`));
    await page.goto(`/empresa/talento/${codigo}`);
    expect((await respuesta).status()).toBe(200);

    await expect(page.getByRole('heading', { name: 'Perfil resumido' })).toBeVisible();
    await expect(page.getByText('Encargado de bodega')).toBeVisible();
    const texto = await page.locator('main').innerText();
    for (const oculto of [publico.empresa, publico.descripcion, 'Vecino Prueba E2E', vecino.email]) {
      expect(texto).not.toContain(oculto);
    }
  });

  test('E2E-47 la competencia elegida del catálogo llega como filtro a la API', async ({ page }) => {
    await page.goto('/empresa/vitrina');
    await page.waitForResponse((r) => r.url().includes('/api/talentos?'));

    const catalogo = page.waitForResponse((r) => r.url().includes('/api/talentos/competencias'));
    await page.getByText('Competencias', { exact: true }).click();
    expect((await catalogo).status()).toBe(200);
    const filtrada = page.waitForResponse((r) => /competencias=inventario/i.test(r.url()));
    await page.getByRole('checkbox', { name: /^inventario$/i }).check();
    await page.getByRole('button', { name: 'Aplicar filtros' }).click();
    const datos = await (await filtrada).json();

    expect(datos.resultados.map((t) => t.codigoTalento)).toContain(codigo);
    for (const t of datos.resultados) {
      expect(t.competencias.map((c) => c.toLowerCase())).toContain('inventario');
    }
  });

  test('E2E-48 la empresa solicita, la OMIL inicia la gestión y la empresa abre el CV ciego completo', async ({ page }) => {
    await page.goto(`/empresa/talento/${codigo}`);
    const creada = page.waitForResponse((r) => r.url().includes('/api/empresa/intermediaciones') && r.request().method() === 'POST');
    await page.getByRole('button', { name: 'Solicitar a OMIL' }).click();
    await page.getByRole('button', { name: 'Enviar solicitud' }).click();
    const cuerpo = await (await creada).json();
    solicitudId = cuerpo[0].id;
    await expect(page.getByRole('status')).toContainText('enviada a la OMIL');

    // Antes de la gestión OMIL: aparece en Seguimiento sin enlace al CV.
    await page.goto('/empresa/seguimiento');
    const fila = page.locator('article').filter({ hasText: codigo });
    await expect(fila).toContainText('Nueva solicitud');
    await expect(fila.getByRole('link', { name: 'Ver CV ciego' })).toHaveCount(0);

    // La OMIL inicia la gestión (EnGestion): la empresa ya puede abrir el CV ciego.
    expect((await api(tokenDe('admin'), 'PATCH', `/admin/solicitudes-talento/${solicitudId}/autorizar`)).status).toBe(200);

    await page.reload();
    await expect(fila).toContainText('En gestión OMIL');
    const cv = page.waitForResponse((r) => r.url().includes(`/solicitudes-talento/${solicitudId}/cv-ciego`));
    await fila.getByRole('link', { name: 'Ver CV ciego' }).click();
    expect((await cv).status()).toBe(200);

    await expect(page.getByRole('heading', { name: 'CV Ciego completo' })).toBeVisible();
    await expect(page.getByText(publico.empresa)).toBeVisible();
    await expect(page.getByText(publico.descripcion)).toBeVisible();
    const texto = await page.locator('main').innerText();
    expect(texto).not.toContain('Vecino Prueba E2E');
    for (const patron of Object.values(PATRONES_PII)) expect(texto).not.toMatch(patron);
  });

  test('E2E-66 la empresa y la OMIL conversan por el caso con aviso de no leídos', async ({ page, browser }) => {
    expect(solicitudId).toBeTruthy();   // depende de E2E-48
    await page.goto('/empresa/seguimiento');
    const fila = page.locator('article').filter({ hasText: codigo });
    await fila.getByText('Mensajes con la OMIL').click();
    await fila.getByLabel(`Escribir mensaje: Mensajes de ${codigo}`).fill('¿Hay disponibilidad esta semana?');
    await fila.getByRole('button', { name: 'Enviar' }).click();
    await expect(fila.getByRole('list', { name: `Mensajes de ${codigo}` })).toContainText('¿Hay disponibilidad esta semana?');

    // La OMIL no puede filtrar el nombre del vecino a la empresa.
    const filtracion = await api(tokenDe('admin'), 'POST', `/omil/intermediaciones/${solicitudId}/mensajes`, { contenido: 'Habla con Vecino Prueba E2E' });
    expect(filtracion.status).toBe(400);

    const omil = await browser.newContext({ storageState: sesion('admin') });
    try {
      const admin = await omil.newPage();
      await admin.goto('/admin/seguimiento');
      await admin.getByPlaceholder(/Buscar código/).fill(codigo);
      const caso = admin.locator('article').filter({ hasText: codigo });
      await expect(caso).toContainText('1 mensaje sin leer');
      await caso.getByRole('button', { name: 'Gestionar caso' }).click();
      await expect(admin.getByRole('list', { name: 'Mensajes con la empresa' })).toContainText('¿Hay disponibilidad esta semana?');
      await admin.getByLabel('Escribir mensaje: Mensajes con la empresa').fill('Sí, coordinamos el jueves.');
      await admin.getByRole('button', { name: 'Enviar' }).click();
      await expect(admin.getByRole('list', { name: 'Mensajes con la empresa' })).toContainText('Sí, coordinamos el jueves.');
    } finally {
      await omil.close();
    }

    await page.reload();
    await expect(fila).toContainText('1 sin leer');
    await fila.getByText('Mensajes con la OMIL').click();
    await expect(fila.getByRole('list', { name: `Mensajes de ${codigo}` })).toContainText('Sí, coordinamos el jueves.');
    await expect(fila).not.toContainText('sin leer');
  });

  test('E2E-78 la OMIL ve en el caso el teléfono que la empresa edita en su perfil', async ({ page, browser }) => {
    expect(solicitudId).toBeTruthy();   // depende de E2E-48
    const original = (await api(tokenDe('empresa'), 'GET', '/empresas/me')).body.telefono ?? '';
    const guardar = async (telefono) => {
      await page.goto('/empresa/perfil');
      await page.getByRole('button', { name: 'Editar' }).click();
      await page.getByLabel('Teléfono de contacto').fill(telefono);
      await page.getByRole('button', { name: 'Guardar' }).click();
      await expect(page.getByText('Perfil actualizado correctamente.')).toBeVisible();
    };
    const omil = await browser.newContext({ storageState: sesion('admin') });
    try {
      const admin = await omil.newPage();
      const abrirCaso = async () => {
        await admin.goto('/admin/seguimiento');
        await admin.getByPlaceholder(/Buscar código/).fill(codigo);
        await admin.locator('article').filter({ hasText: codigo }).getByRole('button', { name: 'Gestionar caso' }).click();
      };
      await guardar('+56 9 1234 5678');
      await abrirCaso();
      await expect(admin.getByRole('link', { name: '+56 9 1234 5678' })).toBeVisible();

      await guardar('');
      await abrirCaso();
      await expect(admin.getByText('Teléfono no informado')).toBeVisible();
    } finally {
      await omil.close();
      await guardar(original);
    }
  });

  test('E2E-64 la empresa registra la etapa, anota y descarta el caso derivado', async ({ page }) => {
    expect(solicitudId).toBeTruthy();   // depende de E2E-48
    const derivada = await api(tokenDe('admin'), 'PATCH', `/omil/intermediaciones/${solicitudId}/estado`, { estado: 'DerivadoEmpresa', observacion: 'Derivación E2E.' });
    expect(derivada.status).toBe(200);

    await page.goto('/empresa/seguimiento');
    const fila = page.locator('article').filter({ hasText: codigo });
    await fila.getByLabel(`Etapa de ${codigo}`).selectOption('Entrevista');
    await expect(fila).toContainText('En entrevista');

    await fila.getByText('Notas internas').click();
    await fila.getByLabel(`Nueva nota para ${codigo}`).fill('Coordinar segunda entrevista.');
    await fila.getByRole('button', { name: 'Agregar' }).click();
    await expect(fila.getByRole('listitem')).toContainText('Coordinar segunda entrevista.');

    await fila.getByRole('button', { name: 'No seleccionado' }).click();
    await fila.getByLabel(/Motivo del descarte/).fill(MOTIVO_CIERRE);
    await fila.getByRole('button', { name: 'Confirmar descarte y cerrar el caso' }).click();
    await expect(fila).toHaveCount(0);   // cerrado: sale de Seguimiento
    solicitudId = null;   // afterAll ya no debe cerrarla

    // La OMIL ve la etapa y el motivo; la nota interna no le llega.
    const { body: detalle } = await api(tokenDe('admin'), 'GET', `/omil/intermediaciones/${derivada.body.id}`);
    expect(detalle.etapaEmpresa).toBe('Entrevista');
    expect(detalle.motivoCierre).toBe(MOTIVO_CIERRE);
    expect(JSON.stringify(detalle)).not.toContain('Coordinar segunda entrevista.');
  });

  test('E2E-80 la OMIL ve en la bandeja y en el caso que la empresa no seleccionó al talento', async ({ browser }) => {
    const contexto = await browser.newContext({ storageState: sesion('admin') });
    try {
      const omil = await contexto.newPage();
      await omil.goto('/admin/seguimiento');
      const fila = omil.locator('article').filter({ hasText: codigo }).first();
      await expect(fila).toContainText('No seleccionado por la empresa');
      await expect(fila).not.toContainText('En entrevista');
      await fila.getByRole('button', { name: 'Gestionar caso' }).click();
      await expect(omil.getByRole('dialog').getByText('No seleccionado por la empresa', { exact: true })).toBeVisible();
    } finally {
      await contexto.close();
    }
  });

  test('E2E-57 la solicitud cerrada sale de Seguimiento y queda en Historial', async ({ page }) => {
    expect(solicitudId).toBeNull();   // E2E-64 la cerró desde la pantalla de la empresa

    await page.goto('/empresa/seguimiento');
    await expect(page.getByText(/\d+ en total/)).toBeVisible();   // la lista ya cargó
    await expect(page.locator('article').filter({ hasText: codigo })).toHaveCount(0);

    await page.goto('/empresa/historial');
    await expect(page.locator('article').filter({ hasText: codigo })).toContainText('Cerrada sin colocación');
  });
});

test('E2E-58 el panel de la empresa muestra razón social y nombre, sin el correo', async ({ page }) => {
  const token = tokenDe('empresa');
  const { body: empresa } = await api(token, 'GET', '/empresas/me');
  const { body: miembros } = await api(token, 'GET', '/empresas/me/usuarios');
  const yo = miembros.find((m) => m.email === EMPRESA_APROBADA);
  expect(yo, 'la sesión empresa debe ser la cuenta de demo').toBeTruthy();

  await page.goto('/empresa/dashboard');
  await expect(page.getByRole('heading', { name: `Bienvenido/a, ${empresa.razonSocial}` })).toBeVisible();
  await expect(page.locator('main').getByText(yo.nombreCompleto).first()).toBeVisible();
  expect(await page.locator('main').innerText()).not.toContain(EMPRESA_APROBADA);
});
