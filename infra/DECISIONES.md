# Decisiones del despliegue en Azure

Registro para justificar cada decisión: qué se eligió, qué se descartó, por qué y con qué evidencia.
Cómo ejecutar el despliegue: README, sección "Despliegue en Azure". Estado de las tareas: `.azure/plan.copilotmd`.

**Alcance:** entorno de prueba con datos ficticios. La instalación final se hará en servidores de la OMIL.

## Resumen

| N.º | Tema | Decisión | Estado |
|---|---|---|---|
| D1 | Propósito | Azure solo para pruebas | Decidida |
| D2 | Rama y reversión | Trabajar en `develop`; volver a `2ebfb49` si falla | Decidida |
| D3 | Ejecución | Azure Container Apps, una réplica como máximo | Decidida |
| D4 | Base de datos | Azure SQL Database, oferta gratuita | Decidida |
| D5 | Región | Sudáfrica Norte | Decidida |
| D6 | Archivos | Blob Storage privado con identidad administrada | Decidida |
| D7 | Método | Bicep y Azure CLI desde el PC | Decidida |
| D8 | Permisos en la base | La API usa una cuenta sin administración | Decidida |
| D9 | Red de la base | Acceso desde servicios de Azure, con usuario y contraseña | Aceptada solo para la prueba |
| D10 | Dominio y modo | Dominio de Azure y `Staging` | Decidida |
| D11 | Cuentas ficticias | Claves distintas de las publicadas en el repositorio | Decidida |
| D12 | Imágenes | Construirlas desde el commit | Decidida |

## Detalle

### D1. Azure solo para pruebas
- **Decisión:** validar en la nube y luego instalar en servidores de la OMIL. Definida por el responsable del proyecto el 12/12/2026.
- **Consecuencia:** la OMIL no necesita aceptar Azure SQL en lugar de SQL Server 2019, el motor del requisito municipal. El entorno de Azure se elimina al terminar.

### D2. Rama única y punto de reversión
- **Decisión:** integrar todo en `develop`. `develop-gm` queda sin cambios en `2ebfb49`, la última versión aprobada.
- **Evidencia:** tras integrar, el frontend era idéntico al de `develop-gm` y pasaron 334 pruebas de API y 84 de navegador.

### D3. Azure Container Apps
- **Por qué:** ejecuta las mismas imágenes Docker usadas en local y se suspende sin uso.
- **Descartado:** una máquina virtual, porque cobra mientras está encendida y hay que administrarla.
- **Límite:** una sola réplica, porque el control de intentos de inicio de sesión se guarda en memoria y no se comparte entre copias.
- **Costo aceptado:** el primer acceso tras una pausa es lento. Por eso el frontend espera hasta 90 segundos y la API reintenta la conexión a la base.

### D4. Azure SQL Database, oferta gratuita
- **Por qué:** mantiene SQL Server como motor, sin costo. Si agota la cuota del mes se pausa en vez de cobrar (`AutoPause`).
- **Descartado:** SQL Server 2019 en una máquina virtual, por costo y administración.
- **Adaptación:** Azure SQL no admite `USE` para cambiar de base; `database/migrate.sh` lo omite al ejecutar, sin modificar los scripts originales.
- **Riesgo:** Azure SQL no es exactamente SQL Server 2019. El entorno local sigue usando la versión 2019 para comprobar la compatibilidad.
- **Nivel de compatibilidad:** la base se creó en 170 (valor por defecto de Azure; medido el 17/12/2026) y el 24/12/2026 se bajó a 150, el de SQL Server 2019, para que el piloto rechace el mismo T-SQL que el servidor municipal y su optimizador se comporte igual (`ALTER DATABASE CURRENT SET COMPATIBILITY_LEVEL = 150`; se revierte con 170).

### D5. Región
- **Decisión:** Sudáfrica Norte, la única región permitida por la cuenta que crea Azure SQL con la oferta gratuita.

La suscripción Azure for Students limita las regiones con una política. Consultas hechas a la cuenta el 12/12/2026:

| Región | ¿Permitida? | ¿Crea Azure SQL? | ¿Oferta gratuita? |
|---|---|---|---|
| Chile Central | No | — | — |
| Brasil Sur | Sí | No, restringida | — |
| Canadá Central | Sí | No, restringida | — |
| Norte-centro de EE. UU. | Sí | No, restringida | — |
| Nueva Zelanda Norte | Sí | Sí | **No** |
| Sudáfrica Norte | Sí | Sí | **Sí** |

- **Secuencia:** se planificó Chile Central; la política la descartó. Se eligió Brasil Sur por cercanía; Azure SQL la descartó. Se eligió Nueva Zelanda Norte entre las dos restantes.
- **Error detectado:** al elegir Nueva Zelanda Norte se comprobó la disponibilidad de Azure SQL, pero no la de la oferta gratuita. La simulación (`what-if`) tampoco lo advirtió. El despliegue falló con `ProvisioningDisabled: Provisioning of free limit database is not supported for provided service level objective or region`.
- **Corrección:** se borró el grupo, que no tenía datos, y se creó en Sudáfrica Norte. El soporte de la oferta se comprueba en la API de capacidades de Azure SQL (`supportedFreeLimitExhaustionBehaviors`).
- **Alternativas comparadas:**

| Alternativa | Base de datos | Costo fijo total aproximado |
|---|---|---|
| Sudáfrica Norte | Gratuita, se suspende sin uso | US$5 al mes |
| Nueva Zelanda Norte, plan Basic | De pago, siempre encendida, 5 DTU y 2 GB | US$10,6 al mes |

- **Distancia de red:** la medición desde el PC no fue concluyente y no se usó para decidir.
- **Datos reales:** no se cargan en este entorno, por lo que la ubicación no afecta datos personales de vecinos.

### D6. Archivos en Blob Storage privado
- **Por qué:** el disco de un contenedor se pierde al reiniciarse. Los comprobantes contienen datos personales, así que el contenedor no tiene acceso público.
- **Seguridad:** la API entra con identidad administrada; las claves de la cuenta de almacenamiento están deshabilitadas.
- **Pendiente para la OMIL:** la API exige `AzureBlob` fuera de `Development`. Antes de instalar allá hay que permitir almacenamiento local.

### D7. Bicep y Azure CLI
- **Por qué:** la infraestructura queda escrita, revisable y repetible, y se puede simular y borrar completa.
- **Descartado:** crear recursos a mano en el portal (no deja registro reproducible) y un pipeline de integración continua (innecesario para una prueba breve).
- **Secretos:** se generan en `infra/secretos.env`, que git ignora.

### D8. Cuenta restringida para la API
- **Por qué:** si la API se viera comprometida, su cuenta puede leer y escribir datos, pero no cambiar la estructura ni administrar el servidor. El administrador solo se usa en las migraciones.

### D9. Acceso de red a la base
- **Decisión:** permitir conexiones desde servicios de Azure. La regla incluye servicios de otros clientes; la protección es el usuario y la contraseña.
- **Descartado para la prueba:** red privada, por su costo.
- **Límite:** no es aceptable con datos reales.

### D10. Dominio de Azure y modo `Staging`
- **Por qué:** el dominio de Azure incluye HTTPS sin costo. `Production` exige textos de privacidad definitivos, que debe entregar la municipalidad.

### D11. Claves de las cuentas ficticias
- **Por qué:** el repositorio es público y contiene las claves demo de uso local. En un sitio abierto a internet cualquiera podría entrar con ellas.
- **Decisión:** `demo/cargar-demo.sh` usa en Azure claves aleatorias guardadas en `infra/secretos.env`, y se niega a cargar si faltan.

### D12. Imágenes construidas desde el commit
- **Por qué:** así cada imagen corresponde exactamente a una versión del código, y los archivos sin versionar nunca se publican.

## Costos

Precios públicos de Microsoft consultados el 12/12/2026, sin impuestos, en US$ por día:

| Concepto | Nueva Zelanda Norte | Sudáfrica Norte |
|---|---|---|
| Registro de imágenes Basic | 0,1666 | 0,1666 |
| Azure SQL Basic (solo si no se usa la oferta gratuita) | 0,1860 | 0,2350 |

Container Apps, almacenamiento y logs dependen del uso; se espera un gasto mínimo. Los logs tienen un tope de 0,1 GB al día.

## Bitácora

| Fecha | Acción | Resultado |
|---|---|---|
| 12/12/2026 | Integración en `develop` y pruebas locales | 334 de API y 84 de navegador aprobadas |
| 12/12/2026 | Simulación local de Azure con cuenta restringida | 25 migraciones y pruebas SQL correctas |
| 12/12/2026 | `develop` publicado en GitHub (`9e3b3e1`) | Correcto |
| 12/12/2026 | Registro de seis servicios en la suscripción | Correcto, sin costo |
| 12/12/2026 | `simular` en Nueva Zelanda Norte | 12 recursos por crear, sin errores |
| 12/12/2026 | `base` en Nueva Zelanda Norte | **Falló la base de datos**; se crearon los demás recursos |
| 12/12/2026 | Borrado del grupo y `base` en Sudáfrica Norte | Correcto; base gratuita activa con `AutoPause` |
| 12/12/2026 | `migrar` | 25 migraciones aplicadas; regla temporal de acceso retirada |
| 12/12/2026 | `apps`, versión `ba62cf2` | API y web publicadas; salud `Healthy` |
| 12/12/2026 | Carga de datos ficticios | 9 vecinos, 3 empresas y 1 intermediación |
| 12/12/2026 | `apps`, versión `131b78d` | Acceso a cambiar contraseña, aviso en recuperar contraseña y teléfono de la empresa; sin migraciones nuevas |
| 12/12/2026 | Presupuesto de US$5 creado en la cuenta de facturación | No aparece al consultar la suscripción, solo en la cuenta de facturación |
| 12/12/2026 | Contraseña OMIL cambiada; correo, clave y RUN iniciales retirados de Azure | `apps`, versión `ecbc730`; salud `Healthy` |
| 13/12/2026 | `migrar` y `apps`, versión `b4ea821` | V26 aplicada; edición del talento por la OMIL (T-06), descarte de la empresa (T-08) y alta presencial de talentos y empresas (T-07); salud `Healthy` |
| 13/12/2026 | `apps`, versión `c1ddd70` | Sin migraciones; alta de usuarios de empresa por la OMIL (T-07) y corrección de fechas; salud `Healthy` |
| 13/12/2026 | `migrar` y `apps`, versión `1019f73` | V27 aplicada; entrega del contacto del talento a la empresa derivada, con autorización y registro; salud `Healthy` |
| 13/12/2026 | `apps`, versión `684ed85` | Sin migraciones; compartir el contacto después de derivar y registrar la autorización firmada; salud `Healthy` |
| 13/12/2026 | Cuenta OMIL ficticia para las pruebas de la OMIL | Creada con `ADMIN_*`, que luego se vaciaron y retiraron de Azure (`apps`, misma versión); clave en `infra/secretos.env` |
| 15/12/2026 | `apps`, versión `25d3690` | Sin migraciones; integra `develop-gm` (PR #1): arreglos de móvil, mensajes de error en español y diagramas; salud `Healthy` |
| 17/12/2026 | `apps`, versión `c88691e` | Sin migraciones; integra `develop-gm` (PR #2 y commits posteriores): derivar solo con contacto autorizado, sin la página Historial de procesos, documentación y manual; salud `Healthy` |
| 24/12/2026 | `apps`, código de `fb3b517` | Sin migraciones; corrige el campo de renta esperada y un texto de Ayuda (comprobado en el JavaScript publicado); salud `Healthy` |
| 24/12/2026 | Nivel de compatibilidad de la base: de 170 a 150 | Correcto; `sys.databases` devuelve 150 |

## Pruebas en Azure (12/12/2026)

| Prueba | Resultado |
|---|---|
| Recorrido en navegador de las páginas del menú como vecino, empresa y OMIL | Sin errores |
| Registro, aprobación de la OMIL y solicitud de intermediación | Correcto |
| Comprobante y logo: subir y descargar | Archivos idénticos (SHA-256) |
| Comprobante tras detener e iniciar la API | Se conserva |
| Acceso anónimo a Blob Storage | Rechazado |
| Vecina intentando usar funciones de la OMIL | 403 |
| Estadísticas de la OMIL sin sesión | 401 |
| Petición desde otro sitio web (CORS) | No autorizada |
| HTTP | Redirige a HTTPS |
| Swagger | No publicado (404) |
| Logs de la API | 0 fallas; búsqueda de correos, un RUN de prueba, tokens y claves: sin coincidencias |
| Arranque de la API con la base activa | 5 s |
| Respuesta desde Chile con conexión nueva | Cerca de 2 s |

**Sin probar:** el tiempo de arranque con la base en pausa, la restauración de respaldos y la carga de muchos usuarios. Las 84 pruebas de navegador se ejecutaron en local, no en Azure, para no llenar la base de datos de prueba.

## Pendientes

- Borrar el entorno al terminar: `bash infra/desplegar.sh borrar`.
- Antes de instalar en la OMIL: almacenamiento local, HTTPS, dominio, respaldos, licencia de SQL Server y textos de privacidad.
