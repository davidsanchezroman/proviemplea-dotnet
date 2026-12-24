# Seguridad

ProviEmplea maneja datos personales de vecinos de Providencia (RUN, domicilio, comprobantes de residencia y, con autorización aparte, el indicador de la Ley 21.015). Este archivo resume cómo reportar un problema, qué se revisó y qué riesgos se aceptaron conscientemente.

## Cómo reportar una vulnerabilidad

No abras un *issue* público. Usa el aviso privado de GitHub (pestaña *Security* → *Report a vulnerability*), si el repositorio lo tiene activo, o escribe directamente a los integrantes del equipo indicados en el [README](README.md#equipo-y-cliente). Incluye la ruta o pantalla afectada, los pasos para reproducirlo y qué datos quedan expuestos. No pruebes contra el piloto de Azure con datos reales ni ejecutes escaneos automáticos contra él.

## Versiones con soporte

Solo la rama principal del repositorio. El piloto en Azure contiene únicamente datos ficticios.

## Controles principales

- **CV ciego por diseño.** La vitrina lee la vista `vw_cv_ciego`, que no tiene nombre, RUN, correo, teléfono ni domicilio. Los textos libres que llegan a la vitrina pasan por un detector de datos personales. Una prueba (`AuditoriaPiiApiTests`) recorre todas las rutas GET como empresa y como anónimo buscando datos personales en las respuestas.
- **Consentimiento y derechos del titular.** Consentimientos versionados (datos personales, inclusión laboral y contacto con empresas), exportación de los datos propios y solicitud de anonimización.
- **Auditoría.** Cada acceso de la OMIL a datos personales y cada vista de un CV ciego quedan registrados. La bitácora de intermediación no admite cambios ni borrados (trigger en la base).
- **Autenticación.** JWT con emisor, audiencia y vencimiento validados (60 minutos); el token de una cuenta desactivada se rechaza en el acto. Límite de 10 inicios de sesión por minuto por IP y de 10 cambios de contraseña por minuto por cuenta.
- **Autorización.** Rutas `/me/` que toman el id del token, nunca de la URL; roles `Vecino`, `Empresa` y `AdminOMIL` revisados en la API. La empresa nunca recibe contacto del vecino sin su autorización expresa.
- **Archivos.** Comprobantes y logos validados por contenido (no solo por extensión), sin acceso público y con tamaño máximo.
- **Configuración.** Sin secretos en archivos versionados. En producción la API no arranca sin clave JWT, con `AllowedHosts=*`, con orígenes CORS sin HTTPS ni con la política de privacidad provisoria. HSTS, sin cabecera `Server`, `nosniff` y CSP estricta en la interfaz. Contenedores sin root. SQL Server local escucha solo en `127.0.0.1`.

## Revisiones realizadas

| Fecha | Revisión | Resultado |
|---|---|---|
| 06/12/2026 | OWASP ZAP: pasivo a la interfaz y activo a la API, en un stack aislado (`tests/carga/run-zap.sh`) | Sin alertas altas. Interfaz: 1 media (`style-src 'unsafe-inline'` en la CSP, aceptada) y 1 baja. API: 0 medias y 2 bajas |
| 08/12/2026 | Revisión de código completa (metodología `claude-code-security-review`: backend, base e infraestructura, interfaz) | 2 hallazgos medios, ambos corregidos: reactivación de una cuenta desactivada vía anonimización (`c39362c`) y SQL Server expuesto en todas las interfaces (`8f0d4d9`, clave SA rotada) |
| 08/12/2026 | Endurecimiento para producción (PB_20, fase A) | Forwarded headers, HSTS, `AllowedHosts`, rechazo de tokens de cuentas inactivas, nginx sin root |
| 08/12/2026 | Carga con k6: 50 usuarios, 5.000 perfiles (`tests/carga/run-carga.sh`) | p95 de 251 ms (meta: 1,2 s) y 0 % de errores en 6.941 peticiones |
| 19/12/2026 | OWASP ZAP, segunda corrida en el stack aislado | Sin alertas altas. Interfaz: 1 media (la misma de `style-src`, aceptada), 1 baja y 4 informativas. API: sin fallos y 2 avisos |
| 19/12/2026 | Carga con k6, mismas condiciones, con el equipo dedicado a la prueba | p95 de 265 ms y 0 % de errores en 6.896 peticiones. Ese día, con la demo y otras tareas en el mismo equipo, una corrida dio 771 ms y dos dieron 1,4 s, sobre la meta |

Los informes completos quedan en `tests/seguridad/resultados/` y `tests/carga/resultados/`, que no se versionan.

## Riesgos aceptados y pendientes

| Riesgo | Por qué se acepta | Cuándo resolverlo |
|---|---|---|
| El token no se revoca al cambiar la contraseña | Dura 60 minutos; una cuenta desactivada sí se rechaza de inmediato | Si se agregan tokens de renovación |
| La clave SA antigua quedó en el historial público de Git | Se rotó el 08/12; quien tenga una base creada con ella debe rotarla también | Ya mitigado |
| La CSP de la interfaz permite estilos en línea | Lo exigen componentes de la interfaz heredada | Al migrar esos estilos a clases |
| Política de privacidad y textos de consentimiento provisorios | Los debe entregar la OMIL con su área jurídica; producción no arranca con ellos | Antes de la instalación municipal |
| Sin verificación de correo para empresas | No hay servidor de correo; la OMIL valida cada empresa a mano | Cuando la municipalidad entregue un servidor de correo |
| Instalación en IIS sin probar en el servidor municipal | No hubo acceso a la nube privada IFX. Se probó en un equipo local con IIS 10 Express ([guía](docs/instalacion-servidor-municipal.md)) | Cuando TI entregue un entorno de pruebas |
