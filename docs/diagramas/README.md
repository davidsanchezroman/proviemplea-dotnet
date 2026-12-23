# Diagramas de ProviEmplea

Los diez diagramas describen la versión final del sistema. Son los mismos que usa el [informe final](../documentacion/Informe_Final_ProviEmplea.pdf).

El 22/12/2026 se compararon con el código, con las tablas y claves foráneas de la base creada por las migraciones `V1` a `V27`, con `docker-compose.yml` y con los archivos Bicep de `infra/`.

## Arquitectura

| Diagrama | Qué muestra | Se comparó con | Imagen |
|---|---|---|---|
| C4 nivel 1: contexto | Quién usa el sistema y qué quedó fuera de él | Roles y alcance final | [PNG](c4-contexto.png) |
| C4 nivel 2: contenedores | Las cuatro piezas que levanta Docker Compose | `docker-compose.yml` | [PNG](c4-contenedores.png) |
| C4 nivel 3: componentes de la API | Controladores, servicios, apoyo y acceso a datos | `backend/` | [PNG](c4-componentes-api.png) |
| Despliegue en Azure | El piloto con datos ficticios | `infra/base.bicep`, `infra/apps.bicep` | [PNG](despliegue-azure.png) |
| Despliegue municipal | La instalación objetivo en Windows Server 2019 e IIS. No se ha probado en ese servidor | [Guía de instalación](../instalacion-servidor-municipal.md) | [PNG](despliegue-municipal.png) |

## Modelo entidad-relación

Las 25 tablas del negocio van en dos diagramas para que se lean impresas. Falta solo `__SchemaVersions`, la tabla de control de las migraciones.

| Diagrama | Qué muestra | Imagen |
|---|---|---|
| Parte 1 | Cuentas, empresas, consentimientos y auditoría | [PNG](mer-cuentas-privacidad.png) |
| Parte 2 | Perfil laboral, intermediación y tablas heredadas sin uso | [PNG](mer-perfil-intermediacion.png) |

Las entidades principales muestran sus columnas más importantes. Para no llenar el dibujo se omiten algunas claves foráneas secundarias: el autor de cada registro de auditoría, bitácora, mensaje, nota o aviso (hacia `Usuarios`), el perfil consultado en `AuditoriaAccesoPii`, y la categoría y la comuna de `OfertasLaborales`. El esquema físico completo está en `database/V*.sql`.

## Comportamiento

| Diagrama | Qué muestra | Se comparó con | Imagen |
|---|---|---|---|
| Casos de uso | Lo que hace cada actor en el alcance final | Pantallas y permisos por rol | [PNG](casos-de-uso.png) |
| Flujo de intermediación | La secuencia desde el registro hasta la colocación | `IntermediacionService.cs` | [PNG](flujo-intermediacion.png) |
| Estados de una solicitud | Por qué estados pasa un caso y qué exige cada cambio | `TransicionPermitida`, en `IntermediacionService.cs` | [PNG](estados-intermediacion.png) |
