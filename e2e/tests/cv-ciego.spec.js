// CV ciego de punta a punta (PB_09, RF_02, PB_14): un vecino nuevo carga su perfil, un estudio y una
// experiencia por la API. La vitrina publica el resumen (cargo y años, sin empleador ni descripción);
// el CV completo (empresa y descripción) llega solo por /cv-ciego cuando la OMIL autoriza la solicitud.
// Institución, datos personales y renta exacta nunca. No depende de los datos de demo.
// El vecino @e2e.invalid se rechaza y la solicitud se cierra al terminar.
import { test, expect } from '@playwright/test';
import { api, loginApi, PATRONES_PII, registrarVecinoE2E, tokenDe } from '../soporte.js';

const CON_LOGIN = 150_000;   // loginApi espera 61 s si choca con el límite de 10 logins/min
const MOTIVO_LIMPIEZA = 'Vecino de prueba E2E, se rechaza al terminar.';
const MOTIVO_CIERRE = 'Solicitud de prueba E2E, se cierra al terminar.';

test.describe('CV ciego en la vitrina', () => {
  test('E2E-39 la vitrina publica el resumen y el CV completo llega solo con la solicitud autorizada', async () => {
    test.setTimeout(CON_LOGIN);
    const vecino = await registrarVecinoE2E('8');
    let solicitudId;
    try {
      // DetectorPii rechaza dígitos largos y palabras del nombre ("Vecino Prueba E2E"): textos con letras.
      const marca = [...vecino.sufijo].map((d) => 'abcdefghij'[d]).join('');
      const carrera = `Analista de datos ${marca}`;
      const institucion = `Instituto Reservado ${marca}`;
      const publico = { empresa: `Comercial Visible ${marca}`, descripcion: `Tareas de reporte ${marca}` };
      const { token } = await loginApi(vecino.email, vecino.password);

      const perfil = await api(token, 'PUT', '/vecinos/me/perfil', {
        carreraOcupacion: carrera, nivelEducacional: 'Técnica', anosExperiencia: 5, pretensionRenta: 950000,
        competencias: ['Power BI', 'SQL Server', 'power bi'], idiomas: [{ nombre: 'Inglés', nivel: 'Avanzado' }],
        resumenLaboral: `Analista enfocada en reportes ${marca}`,
      });
      expect(perfil.status).toBe(201);
      expect([...perfil.body.competencias].sort()).toEqual(['Power BI', 'SQL Server']);   // sin duplicados
      const estudio = await api(token, 'POST', '/vecinos/me/perfil/estudios', {
        titulo: 'Técnico en analítica', nivelEducacional: 'Técnica', institucion,
        fechaInicio: '2018-03-01', fechaTermino: '2020-12-15', enCurso: false,
      });
      expect(estudio.status).toBe(201);
      const experiencia = await api(token, 'POST', '/vecinos/me/perfil/experiencias', {
        cargo: 'Analista de reportes', empresa: publico.empresa, descripcion: publico.descripcion,
        fechaInicio: '2021-01-04', actualmenteTrabajando: true,
      });
      expect(experiencia.status).toBe(201);
      // Un cargo con un correo no se acepta: llegaría a la vitrina.
      const conPii = await api(token, 'POST', '/vecinos/me/perfil/experiencias', {
        cargo: 'Contacto vecina@correo.cl', empresa: publico.empresa, fechaInicio: '2021-01-04', actualmenteTrabajando: true,
      });
      expect(conPii.status).toBe(400);
      expect(Object.keys(conPii.body.errors ?? {})).toContain('Cargo');

      // Pendiente: aún no aparece. Aprobado por la OMIL: aparece.
      const buscar = () => api(tokenDe('empresa'), 'GET', `/talentos?carrera=${encodeURIComponent(carrera)}`);
      expect((await buscar()).body.totalResultados).toBe(0);
      expect((await api(tokenDe('admin'), 'PATCH', `/admin/vecinos/${vecino.id}/estado`, { estado: 'Aprobada' })).status).toBe(200);

      const vitrina = await buscar();
      expect(vitrina.body.totalResultados).toBe(1);
      const talento = vitrina.body.resultados[0];
      expect(talento.codigoTalento).toBe(perfil.body.codigoTalento);
      expect([...talento.competencias].sort()).toEqual(['Power BI', 'SQL Server']);
      expect(talento.idiomas).toEqual([{ nombre: 'Inglés', nivel: 'Avanzado' }]);
      expect(talento.resumenLaboral).toBe(`Analista enfocada en reportes ${marca}`);
      // Comparación exacta a propósito: si el DTO anónimo suma un campo (p. ej. institución), la prueba falla.
      expect(talento.antecedentesEducacionales).toEqual([
        { nivelEducacional: 'Técnica', anioEgreso: 2020, carrera: 'Técnico en analítica', enCurso: false },
      ]);
      expect(talento.experienciasLaborales).toEqual([
        { cargo: 'Analista de reportes', anioInicio: 2021, anioTermino: null, actualmenteTrabajando: true },
      ]);
      expect(talento.rangoRenta).toBe('$800.000 - $1.199.999');   // se publica el rango, no el monto

      // El detalle por código entrega el mismo resumen.
      const detalle = await api(tokenDe('empresa'), 'GET', `/talentos/${talento.codigoTalento}`);
      expect(detalle.status).toBe(200);
      expect(detalle.body).toEqual(talento);

      const crudo = JSON.stringify([vitrina.body, detalle.body]);
      for (const texto of [institucion, publico.empresa, publico.descripcion, vecino.email, 'Vecino Prueba E2E', '950000', '950.000']) {
        expect(crudo).not.toContain(texto);
      }
      for (const patron of Object.values(PATRONES_PII)) expect(crudo).not.toMatch(patron);

      // Con la solicitud autorizada por la OMIL, la empresa recibe el CV completo.
      const creada = await api(tokenDe('empresa'), 'POST', '/empresas/me/solicitudes-talento', { codigosTalento: [talento.codigoTalento] });
      expect(creada.status).toBe(201);
      solicitudId = creada.body[0].id;
      const rutaCv = `/empresas/me/solicitudes-talento/${solicitudId}/cv-ciego`;
      expect((await api(tokenDe('empresa'), 'GET', rutaCv)).status).toBe(403);
      expect((await api(tokenDe('admin'), 'PATCH', `/admin/solicitudes-talento/${solicitudId}/autorizar`)).status).toBe(200);
      const cv = await api(tokenDe('empresa'), 'GET', rutaCv);
      expect(cv.status).toBe(200);
      expect(cv.body.experienciasLaborales).toEqual([
        { empresa: publico.empresa, cargo: 'Analista de reportes', anioInicio: 2021, anioTermino: null,
          descripcion: publico.descripcion, actualmenteTrabajando: true },
      ]);
      const crudoCv = JSON.stringify(cv.body);
      for (const texto of [institucion, vecino.email, 'Vecino Prueba E2E', '950000']) expect(crudoCv).not.toContain(texto);
      for (const patron of Object.values(PATRONES_PII)) expect(crudoCv).not.toMatch(patron);
    } finally {
      if (solicitudId) {
        await api(tokenDe('admin'), 'PATCH', `/omil/intermediaciones/${solicitudId}/estado`, { estado: 'CerradoSinColocacion', observacion: 'Cierre E2E.', motivoCierre: MOTIVO_CIERRE });
      }
      const r = await api(tokenDe('admin'), 'PATCH', `/admin/vecinos/${vecino.id}/estado`, { estado: 'Rechazada', motivo: MOTIVO_LIMPIEZA });
      if (r.status !== 200) console.warn(`Limpieza E2E: no se pudo rechazar al vecino ${vecino.id} (HTTP ${r.status})`);
    }
  });
});
