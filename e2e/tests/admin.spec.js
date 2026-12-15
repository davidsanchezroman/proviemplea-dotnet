// Panel OMIL: revisión y rechazo de un vecino con motivo (RF_06).
// Crea vecinos nuevos con correo @e2e.invalid para no tocar los datos de demo y los
// rechaza al terminar. Las pruebas no dependen de que María Contreras siga Pendiente
// (la OMIL puede aprobarla en una demo en vivo).
import { readFileSync } from 'node:fs';
import { test, expect } from '@playwright/test';
import { API, PDF_MINIMO, api, registrarVecinoE2E as registrarVecinoPrueba, runValido, sesion, tokenDe } from '../soporte.js';

test.use({ storageState: sesion('admin') });

test.describe('Panel OMIL', () => {
  test('E2E-15 el panel lista los vecinos pendientes', async ({ page }) => {
    const vecino = await registrarVecinoPrueba();
    try {
      const respuesta = page.waitForResponse((r) => r.url().includes('/api/admin/vecinos') && r.status() === 200);
      await page.goto('/admin/talentos');
      const datos = await (await respuesta).json();
      expect(datos.totalResultados).toBeGreaterThan(0);
      await expect(page.getByText(datos.resultados[0].email).first()).toBeVisible();
    } finally {
      // Limpieza: el vecino de prueba no queda en la lista de pendientes de la demo.
      const r = await api(tokenDe('admin'), 'PATCH', `/admin/vecinos/${vecino.id}/estado`,
        { estado: 'Rechazada', motivo: 'Vecino de prueba E2E, se rechaza al terminar.' });
      expect(r.status).toBe(200);
    }
  });

  test('E2E-16 rechazar exige un motivo de 10 caracteres y queda registrado', async ({ page }) => {
    const vecino = await registrarVecinoPrueba();
    const { id } = vecino;

    await page.goto(`/admin/talentos/${id}`);
    await expect(page.getByText('Vecino Prueba E2E').first()).toBeVisible();
    // El comprobante subido aparece para revisión.
    await expect(page.getByText('comprobante.pdf')).toBeVisible();

    const motivo = page.getByPlaceholder('Motivo obligatorio al rechazar (mínimo 10 caracteres)');
    await motivo.fill('corto');
    await page.getByRole('button', { name: 'Rechazar' }).click();
    await expect(page.getByText('Debe indicar un motivo de al menos 10 caracteres.')).toBeVisible();

    const patch = page.waitForResponse((r) => r.url().includes(`/api/admin/vecinos/${id}/estado`));
    await motivo.fill('El comprobante no es legible (prueba E2E).');
    await page.getByRole('button', { name: 'Rechazar' }).click();
    expect((await patch).status()).toBe(200);

    const token = await page.evaluate(() => localStorage.getItem('token'));
    const detalle = await fetch(`${API}/admin/vecinos/${id}`, {
      headers: { Authorization: `Bearer ${token}` },
    }).then((r) => r.json());
    expect(detalle.vecino.estadoValidacion).toBe('Rechazada');
    expect(detalle.historial.length).toBeGreaterThan(0);
    // La ficha muestra el historial con el motivo (antes solo estaba en la API).
    await expect(page.getByText('Motivo: El comprobante no es legible (prueba E2E).')).toBeVisible();
  });

  test('E2E-24 "Rechazar" desde el listado lleva a la ficha para indicar el motivo', async ({ page }) => {
    const { id } = await registrarVecinoPrueba();
    await page.goto('/admin/talentos');
    // El listado muestra todos los estados: se filtra por Pendiente para no depender de la paginación.
    await page.locator('select').first().selectOption('Pendiente');
    const fila = page.locator('tr', { hasText: `ID: ${id}` });
    await fila.getByRole('link', { name: 'Rechazar' }).click();
    await expect(page).toHaveURL(new RegExp(`/admin/talentos/${id}$`));

    // Limpieza: se rechaza con motivo para que el vecino de prueba no quede pendiente en la demo.
    await page.getByPlaceholder('Motivo obligatorio al rechazar (mínimo 10 caracteres)')
      .fill('Vecino de prueba E2E, se rechaza al terminar.');
    const patch = page.waitForResponse((r) => r.url().includes(`/api/admin/vecinos/${id}/estado`));
    await page.getByRole('button', { name: 'Rechazar' }).click();
    expect((await patch).status()).toBe(200);
  });

  test('E2E-26 el comprobante de los datos demo es un PDF legible rotulado como ficticio', async ({ page }) => {
    // Solo lectura. María Contreras puede estar Pendiente o Aprobada (si se aprobó en una demo).
    await page.goto('/admin/talentos');
    const token = await page.evaluate(() => localStorage.getItem('token'));
    const auth = { headers: { Authorization: `Bearer ${token}` } };
    let maria;
    for (const estado of ['Pendiente', 'Aprobada']) {
      const lista = await fetch(`${API}/admin/vecinos?estado=${estado}&tamanoPagina=50`, auth).then((r) => r.json());
      maria ??= lista.resultados.find((v) => v.email === 'maria.contreras@demo.cl');
    }
    expect(maria, 'María Contreras debe existir (bash demo/cargar-demo.sh)').toBeTruthy();
    const detalle = await fetch(`${API}/admin/vecinos/${maria.id}`, auth).then((r) => r.json());
    const archivo = await fetch(`${API}/admin/comprobantes/${detalle.comprobantes[0].id}/archivo`, auth);
    expect(archivo.headers.get('content-type')).toContain('application/pdf');
    const texto = Buffer.from(await archivo.arrayBuffer()).toString('latin1');
    expect(texto.startsWith('%PDF-')).toBe(true);
    expect(texto).toContain('DOCUMENTO FICTICIO');
  });

  test('E2E-49 Estadísticas muestra los conteos reales de la API por estado', async ({ page }) => {
    const respuesta = page.waitForResponse((r) => r.url().endsWith('/api/admin/estadisticas') && r.status() === 200);
    await page.goto('/admin/estadisticas');
    const datos = await (await respuesta).json();
    for (const [estado, cantidad] of Object.entries(datos.solicitudesPorEstado)) {
      await expect(page.locator(`li[data-estado="${estado}"]`)).toContainText(`${cantidad} (`);
    }
    await expect(page.getByText('Solicitudes totales').locator('..').locator('..'))
      .toContainText(String(datos.solicitudesTotales));

    // T-09: un rango sin solicitudes deja los conteos en cero y los rankings vacíos.
    const acotada = page.waitForResponse((r) => r.url().includes('desde=2020-01-01') && r.url().includes('hasta=2020-01-31') && r.status() === 200);
    await page.getByLabel('Hasta').fill('2020-01-31');
    await page.getByLabel('Desde').fill('2020-01-01');
    expect((await (await acotada).json()).solicitudesTotales).toBe(0);
    await expect(page.getByRole('region', { name: 'Competencias más solicitadas' })).toContainText('Sin solicitudes en el período');
  });

  test('E2E-67 Exportación descarga el reporte Excel real del rango', async ({ page }) => {
    await page.goto('/admin/exportacion');
    await page.getByLabel('Hasta').fill('2026-12-31');
    await page.getByLabel('Desde').fill('2026-11-01');
    const descarga = page.waitForEvent('download');
    await page.getByRole('button', { name: 'Descargar Excel' }).click();
    const archivo = await descarga;
    expect(archivo.suggestedFilename()).toBe('proviemplea-reporte_2026-11-01_2026-12-31.xlsx');
    const bytes = readFileSync(await archivo.path());
    expect(bytes.subarray(0, 2).toString('latin1')).toBe('PK');   // un .xlsx es un zip
    // Los formatos simulados se retiraron.
    await expect(page.getByRole('button', { name: 'CSV' })).toHaveCount(0);
  });

  test('E2E-68 la OMIL corrige los datos de un vecino y cambiar la comuna lo deja Pendiente', async ({ page }) => {
    const vecino = await registrarVecinoPrueba();
    const admin = tokenDe('admin');
    try {
      expect((await api(admin, 'PATCH', `/admin/vecinos/${vecino.id}/estado`, { estado: 'Aprobada' })).status).toBe(200);
      await page.goto(`/admin/talentos/${vecino.id}`);
      await page.getByRole('button', { name: 'Corregir datos' }).click();
      const form = page.getByRole('form', { name: 'Corregir datos del vecino' });
      await expect(form.getByLabel('Nombre completo')).toHaveValue('Vecino Prueba E2E');
      await form.getByLabel('Teléfono').fill('+56 9 2222 3333');
      await form.getByLabel('Comuna').selectOption({ label: 'Ñuñoa' });
      await expect(form.getByRole('alert')).toContainText('vuelve a Pendiente');
      await form.getByRole('button', { name: 'Guardar corrección' }).click();

      await expect(page.getByText('Datos corregidos.')).toBeVisible();
      await expect(page.getByText('+56 9 2222 3333')).toBeVisible();
      await expect(page.getByText(/RUN .* · Pendiente/)).toBeVisible();
      await expect(page.getByText('Motivo: Comuna rectificada por la OMIL: revalidar la residencia.')).toBeVisible();
    } finally {
      const r = await api(admin, 'PATCH', `/admin/vecinos/${vecino.id}/estado`,
        { estado: 'Rechazada', motivo: 'Vecino de prueba E2E, se rechaza al terminar.' });
      expect(r.status).toBe(200);
    }
  });

  test('E2E-81 la OMIL crea el perfil laboral y los antecedentes de un vecino en atención presencial', async ({ page }) => {
    const vecino = await registrarVecinoPrueba();
    const admin = tokenDe('admin');
    page.on('dialog', (dialogo) => dialogo.accept());   // confirmación de eliminar
    try {
      await page.goto(`/admin/talentos/${vecino.id}`);
      await page.getByRole('link', { name: 'Crear perfil laboral' }).click();
      await expect(page.getByText('Guarda primero el perfil laboral')).toBeVisible();

      const perfil = page.getByRole('region', { name: 'Perfil laboral' });
      await expect(perfil.getByLabel('Marca de inclusión laboral Ley 21.015')).toBeDisabled();   // la autoriza solo el vecino
      await perfil.getByLabel('Carrera u ocupación').fill('Llamar al +56 9 1234 5678');
      await perfil.getByRole('button', { name: 'Guardar perfil' }).click();
      await expect(perfil.getByRole('alert')).toContainText('no puede incluir datos personales');
      await perfil.getByLabel('Carrera u ocupación').fill('Jardinero');
      await perfil.getByLabel('Nivel educacional').selectOption('Media');
      await perfil.getByRole('button', { name: 'Guardar perfil' }).click();
      await expect(page.getByText('Perfil laboral guardado.')).toBeVisible();

      await page.getByRole('button', { name: 'Agregar experiencia' }).click();
      await page.getByLabel('Cargo').fill('Ayudante de jardín');
      await page.getByLabel('Empresa', { exact: true }).fill('Vivero del Sur');
      await page.getByLabel('Fecha de inicio').fill('2022-03-01');
      await page.getByLabel('Es el trabajo actual').check();
      await page.getByRole('button', { name: 'Guardar experiencia' }).click();
      await expect(page.getByText('Experiencia laboral agregada.')).toBeVisible();
      await page.getByRole('button', { name: 'Agregar curso' }).click();
      await page.getByLabel('Nombre del curso').fill('Riego tecnificado');
      await page.getByRole('button', { name: 'Guardar curso' }).click();
      await expect(page.getByText('Curso complementario agregado.')).toBeVisible();
      await page.getByRole('button', { name: 'Eliminar Riego tecnificado' }).click();
      await expect(page.getByText('Curso complementario eliminado.')).toBeVisible();

      await page.reload();
      await expect(perfil.getByLabel('Carrera u ocupación')).toHaveValue('Jardinero');
      await expect(page.getByRole('heading', { name: 'Ayudante de jardín' })).toBeVisible();
    } finally {
      await api(admin, 'PATCH', `/admin/vecinos/${vecino.id}/estado`,
        { estado: 'Rechazada', motivo: 'Vecino de prueba E2E, se rechaza al terminar.' });
    }
  });

  test('E2E-82 cambiar el correo de un vecino pide un motivo y queda en el historial', async ({ page }) => {
    const vecino = await registrarVecinoPrueba();
    const correo = `corregido.${Date.now()}@e2e.invalid`;
    try {
      await page.goto(`/admin/talentos/${vecino.id}`);
      await page.getByRole('button', { name: 'Corregir datos' }).click();
      const form = page.getByRole('form', { name: 'Corregir datos del vecino' });
      await expect(form.getByLabel(/Motivo/)).toHaveCount(0);
      await form.getByLabel('Correo', { exact: true }).fill(correo);
      await form.getByLabel(/Motivo/).fill('El correo se escribió mal al registrarse.');
      await form.getByRole('button', { name: 'Guardar corrección' }).click();
      await expect(page.getByText('Datos corregidos.')).toBeVisible();
      await expect(page.getByText(correo)).toBeVisible();
      await expect(page.getByText('Corrección de la OMIL: Correo. El correo se escribió mal al registrarse.')).toBeVisible();
    } finally {
      await api(tokenDe('admin'), 'PATCH', `/admin/vecinos/${vecino.id}/estado`,
        { estado: 'Rechazada', motivo: 'Vecino de prueba E2E, se rechaza al terminar.' });
    }
  });

  test('E2E-69 la ficha de empresa abre la corrección con los datos actuales sin RUT', async ({ page }) => {
    const { body } = await api(tokenDe('admin'), 'GET', '/admin/empresas?estado=Aprobada&tamanoPagina=1');
    const empresa = body.resultados[0];
    await page.goto(`/admin/empresas/${empresa.id}`);
    await page.getByRole('button', { name: 'Corregir datos' }).click();
    const form = page.getByRole('form', { name: 'Corregir datos de la empresa' });
    await expect(form.getByLabel('Razón social')).toHaveValue(empresa.razonSocial);
    await expect(form.getByLabel('Rubro')).not.toHaveValue('');
    await expect(form.getByLabel(/RUT/)).toHaveCount(0);
    await form.getByRole('button', { name: 'Cancelar' }).click();   // sin guardar: no toca los datos demo
    await expect(form).toHaveCount(0);
  });

  test('E2E-79 la OMIL corrige reseña, modalidad y teléfono de la empresa', async ({ page }) => {
    const { body } = await api(tokenDe('admin'), 'GET', '/admin/empresas?estado=Aprobada&tamanoPagina=1');
    const ruta = `/admin/empresas/${body.resultados[0].id}`;
    const { body: original } = await api(tokenDe('admin'), 'GET', ruta);
    try {
      await page.goto(ruta);
      await page.getByRole('button', { name: 'Corregir datos' }).click();
      const form = page.getByRole('form', { name: 'Corregir datos de la empresa' });
      await form.getByLabel('Reseña').fill('Reseña corregida en oficina.');
      await form.getByLabel('Modalidad de contratación').selectOption('EST');
      await form.getByLabel('Teléfono de contacto').fill('+56 2 2345 6789');
      await form.getByRole('button', { name: 'Guardar corrección' }).click();
      await expect(page.getByRole('status')).toContainText('Datos corregidos');
      await expect(page.getByText('Reseña corregida en oficina.')).toBeVisible();
      await expect(page.getByText('Modalidad: EST')).toBeVisible();
      await expect(page.getByText('Teléfono: +56 2 2345 6789')).toBeVisible();
    } finally {
      const r = await api(tokenDe('admin'), 'PUT', ruta, {
        razonSocial: original.empresa.razonSocial,
        sectorIndustrialId: original.sectorIndustrialId,
        tipoEmpresa: original.empresa.tipoEmpresa,
        beneficios: original.beneficios,
        resenaEmpresa: original.resenaEmpresa,
        modalidadContratacion: original.modalidadContratacion,
        telefono: original.telefono ?? '',
      });
      expect(r.status).toBe(204);
    }
  });

  test('E2E-83 la OMIL crea un talento sin correo, le agrega el correo y la persona cambia su clave', async ({ page, browser }) => {
    const sufijo = Date.now().toString().slice(-7);
    const correo = `presencial.${sufijo}@e2e.invalid`;
    await page.goto('/admin/talentos');
    await page.getByRole('link', { name: 'Crear nuevo talento' }).click();
    const alta = page.getByRole('form', { name: 'Crear nuevo talento' });
    await alta.getByLabel('RUN').fill(runValido(`2${sufijo}`));
    await alta.getByLabel('Nombre completo').fill('Talento Presencial E2E');
    await alta.getByLabel('Comuna').selectOption({ label: 'Providencia' });
    await alta.getByLabel(/Comprobante/).setInputFiles({ name: 'boleta.pdf', mimeType: 'application/pdf', buffer: PDF_MINIMO });
    await alta.getByLabel(/firmó la autorización de tratamiento/).check();
    await alta.getByLabel('Dónde quedó el documento firmado').fill('Folio E2E 83');
    await alta.getByRole('button', { name: 'Crear talento' }).click();
    await expect(page.getByText('Se creó la cuenta de Talento Presencial E2E.')).toBeVisible();
    await expect(page.getByTestId('clave-temporal')).toHaveCount(0);

    await page.getByRole('link', { name: 'Ver ficha' }).click();
    await expect(page.getByText(/Creado por la OMIL: .*Folio E2E 83/)).toBeVisible();
    await expect(page.getByRole('button', { name: 'Entregar acceso' })).toHaveCount(0);
    const id = page.url().split('/').pop();
    await page.getByRole('button', { name: 'Corregir datos' }).click();
    const correccion = page.getByRole('form', { name: 'Corregir datos del vecino' });
    await correccion.getByLabel('Correo', { exact: true }).fill(correo);
    await correccion.getByLabel(/Motivo/).fill('La persona abrió un correo nuevo.');
    await correccion.getByRole('button', { name: 'Guardar corrección' }).click();
    await page.getByRole('button', { name: 'Entregar acceso' }).click();
    const clave = await page.getByTestId('clave-temporal').innerText();

    const contexto = await browser.newContext({ storageState: { cookies: [], origins: [] } });
    try {
      const persona = await contexto.newPage();
      await persona.goto('/login');
      await persona.locator('#correo').fill(correo);
      await persona.locator('#password').fill(clave);
      await persona.locator('button[type="submit"]').click();
      await expect(persona).toHaveURL(/\/cambiar-clave$/);
      await persona.goto('/talento/dashboard');
      await expect(persona).toHaveURL(/\/cambiar-clave$/);
      await persona.getByLabel('Contraseña actual').fill(clave);
      await persona.getByLabel(/^Contraseña nueva/).fill('ClaveE2E2026!');
      await persona.getByLabel('Repite la contraseña nueva').fill('ClaveE2E2026!');
      await persona.getByRole('button', { name: 'Cambiar contraseña' }).click();
      await expect(persona).toHaveURL(/\/talento\/dashboard$/);
      await page.reload();
      await expect(page.getByRole('button', { name: 'Corregir datos' })).toBeVisible();
      await expect(page.getByRole('button', { name: /Entregar acceso|clave temporal/ })).toHaveCount(0);
    } finally {
      await contexto.close();
      await api(tokenDe('admin'), 'PATCH', `/admin/vecinos/${id}/estado`,
        { estado: 'Rechazada', motivo: 'Vecino de prueba E2E, se rechaza al terminar.' });
    }
  });

  test('E2E-84 la OMIL crea una empresa, suma un usuario y el administrador cambia la clave temporal', async ({ page, browser }) => {
    const sufijo = Date.now().toString().slice(-6);
    const correo = `rrhh@empresa8${sufijo}.invalid`;   // patrón que borra demo/limpiar-e2e.sh
    await page.goto('/admin/empresas');
    await page.getByRole('link', { name: 'Crear nueva empresa' }).click();
    const alta = page.getByRole('form', { name: 'Crear nueva empresa' });
    await alta.getByLabel('RUT de la empresa').fill(runValido(`78${sufijo}`));
    await alta.getByLabel('Razón social').fill(`Empresa Presencial ${sufijo}`);
    await alta.getByLabel('Rubro').selectOption({ index: 1 });
    await alta.getByLabel('Tipo de empresa').selectOption('Micro');
    await alta.getByLabel('Comuna').selectOption({ label: 'Providencia' });
    await alta.getByLabel('RUN del representante').fill(runValido(`18${sufijo}`));
    await alta.getByLabel('Nombre completo').fill('Representante E2E');
    await alta.getByLabel('Correo corporativo').fill('alguien@gmail.com');
    await alta.getByLabel(/firmó la autorización/).check();
    await alta.getByLabel('Dónde quedó el documento firmado').fill('Folio E2E 84');
    await alta.getByRole('button', { name: 'Crear empresa' }).click();
    await expect(alta.getByRole('alert')).toContainText('correo corporativo');
    await alta.getByLabel('Correo corporativo').fill(correo);
    await alta.getByRole('button', { name: 'Crear empresa' }).click();
    const primera = await page.getByTestId('clave-temporal').innerText();

    await page.getByRole('link', { name: 'Ver ficha de la empresa' }).click();
    await expect(page.getByText(/Creada por la OMIL: /)).toBeVisible();
    await expect(page.getByText(/Autorización firmada: Folio E2E 84/)).toBeVisible();
    const id = page.url().split('/').pop();
    await page.getByRole('button', { name: 'Generar otra clave temporal' }).click();
    const clave = await page.getByTestId('clave-temporal').innerText();
    expect(clave).not.toBe(primera);

    await page.getByRole('button', { name: 'Crear nuevo usuario' }).click();
    const nuevo = page.getByRole('form', { name: 'Crear nuevo usuario' });
    await nuevo.getByLabel('RUN').fill(runValido(`17${sufijo}`));
    await nuevo.getByLabel('Nombre completo').fill('Reclutadora E2E');
    await nuevo.getByLabel('Correo corporativo').fill('alguien@otro-dominio.cl');
    await nuevo.getByLabel('Rol').selectOption('Reclutador');
    await nuevo.getByLabel(/firmó la autorización/).check();
    await nuevo.getByLabel('Dónde quedó el documento firmado').fill('Folio E2E 84-B');
    await nuevo.getByRole('button', { name: 'Crear usuario' }).click();
    await expect(nuevo.getByRole('alert')).toContainText('dominio de la empresa');
    await nuevo.getByLabel('Correo corporativo').fill(`equipo@empresa8${sufijo}.invalid`);
    await nuevo.getByRole('button', { name: 'Crear usuario' }).click();
    await expect(nuevo).toBeHidden();
    await expect(page.getByTestId('clave-temporal')).not.toHaveText(clave);
    await expect(page.getByText(`equipo@empresa8${sufijo}.invalid · Reclutador`)).toBeVisible();

    const contexto = await browser.newContext({ storageState: { cookies: [], origins: [] } });
    try {
      const persona = await contexto.newPage();
      await persona.goto('/login');
      await persona.locator('#correo').fill(correo);
      await persona.locator('#password').fill(clave);
      await persona.locator('button[type="submit"]').click();
      await expect(persona).toHaveURL(/\/cambiar-clave$/);
      await persona.getByLabel('Contraseña actual').fill(clave);
      await persona.getByLabel(/^Contraseña nueva/).fill('ClaveE2E2026!');
      await persona.getByLabel('Repite la contraseña nueva').fill('ClaveE2E2026!');
      await persona.getByRole('button', { name: 'Cambiar contraseña' }).click();
      await expect(persona).toHaveURL(/\/empresa\/dashboard$/);
    } finally {
      await contexto.close();
      await api(tokenDe('admin'), 'PATCH', `/admin/empresas/${id}/estado`,
        { estado: 'Rechazada', motivo: 'Empresa de prueba E2E, se rechaza al terminar.' });
    }
  });

  test('E2E-56 el envío manual de talentos se retiró y lleva a Seguimiento', async ({ page }) => {
    await page.goto('/admin/envio-talentos');
    await expect(page).toHaveURL(/\/admin\/seguimiento$/);
    await expect(page.getByRole('link', { name: /Envío Talentos/ })).toHaveCount(0);
    await page.goto('/admin/dashboard');
    await expect(page.getByRole('link', { name: /Envío Talentos/ })).toHaveCount(0);
  });
});
