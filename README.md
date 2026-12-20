# ProviEmplea

Portal de empleo inverso con currículum ciego para la Oficina Municipal de Intermediación Laboral (OMIL) de Providencia. Los vecinos publican un perfil profesional sin datos que los identifiquen, las empresas buscan talento por competencias y la OMIL valida cuentas e intermedia cada contacto.

Proyecto del Taller de Integración Profesional (IPSS, Grupo 7, Sección 51).

**Piloto en línea (solo datos ficticios):** <https://proviemplea.whiteground-2aa21a8f.southafricanorth.azurecontainerapps.io>. Las cuentas de prueba se entregan aparte; no se publican en este repositorio.

| Capa | Tecnología |
|---|---|
| Interfaz web | React 19, Vite 8, Tailwind 3, servida con nginx sin root |
| API | ASP.NET Core (.NET 8), Entity Framework Core, JWT |
| Base de datos | SQL Server 2019 (requisito municipal; no se usan funciones exclusivas de 2022). Ver [entornos](#entornos-de-la-base-de-datos) |
| Ejecución | Docker Compose en local; Azure Container Apps en el piloto |
| Pruebas | xUnit con cobertura (coverlet), pruebas T-SQL, Playwright (escritorio y móvil), k6 y OWASP ZAP |

## Contenido

1. [Requisitos](#requisitos)
2. [Instalación y puesta en marcha](#instalación-y-puesta-en-marcha)
3. [Datos y cuentas de demostración](#datos-y-cuentas-de-demostración)
4. [Pruebas](#pruebas)
5. [Arquitectura](#arquitectura)
6. [Despliegue en Azure](#despliegue-en-azure)
7. [Entornos de la base de datos](#entornos-de-la-base-de-datos)
8. [Estructura del repositorio](#estructura-del-repositorio)
9. [Documentación de la API](#documentación-de-la-api)
10. [Privacidad y datos personales](#privacidad-y-datos-personales)
11. [Solución de problemas](#solución-de-problemas)
12. [Estado y pendientes](#estado-y-pendientes)
13. [Antecedentes](#antecedentes)
14. [Equipo y cliente](#equipo-y-cliente)

## Requisitos

- Docker Desktop (en Windows, iniciado antes de levantar el stack).
- Git. En Windows, los scripts `.sh` se ejecutan desde Git Bash.
- Node.js 22, solo para compilar la interfaz fuera de Docker o correr las pruebas de navegador.
- No hace falta instalar .NET: las pruebas de la API corren en un contenedor `dotnet/sdk:8.0`.

## Instalación y puesta en marcha

1. Clonar el repositorio y crear el archivo de entorno a partir de la plantilla (`.env` no se versiona):

   ```bash
   cp .env.example .env
   ```

2. Completar `.env`:

   | Variable | Para qué sirve |
   |---|---|
   | `MSSQL_SA_PASSWORD` | Contraseña de SQL Server: 8 caracteres o más, con mayúsculas, minúsculas, números y símbolos |
   | `JWT_KEY` | Clave para firmar los tokens de sesión (32 bytes o más). Cada integrante genera la suya con `openssl rand -base64 48`. Sin ella la API no arranca |
   | `ADMIN_EMAIL`, `ADMIN_PASSWORD`, `ADMIN_RUN`, `ADMIN_NOMBRE` | Primer funcionario OMIL. La API lo crea al iniciar si el correo no existe. Contraseña de 12 caracteres o más y RUN con dígito verificador válido |
   | `ASPNETCORE_ENVIRONMENT` | `Development` para trabajar en local (habilita Swagger) |
   | `ALLOWED_HOSTS` | Dominios que atiende la API. En `Production` no se acepta `*` |

3. Levantar el stack. El contenedor `db-init` aplica las migraciones antes de que arranque la API:

   ```bash
   docker compose up -d --build
   ```

4. Verificar:

   | Qué | Dónde |
   |---|---|
   | Interfaz web | <http://localhost:3000> |
   | Salud de la API | `curl localhost:5000/api/health` debe responder `"status":"Healthy"` |
   | Swagger (solo `Development`) | <http://localhost:5000/swagger>; el botón **Authorize** acepta el token de sesión |

La interfaz queda compilada con la URL de la API (`VITE_API_URL`, por defecto `http://localhost:5000/api`). Si se cambia, hay que reconstruir el contenedor `frontend`.

### Ejecutar la API fuera de Docker (opcional)

Con la base de datos del stack arriba, los secretos se guardan con `dotnet user-secrets`, que los deja en el perfil del usuario y fuera del repositorio. Nunca se escriben contraseñas en `appsettings*.json`.

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost,1433;Database=ProviEmpleaDB;User Id=sa;Password=<tu MSSQL_SA_PASSWORD>;TrustServerCertificate=true;" --project backend
dotnet user-secrets set "Jwt:Key" "<tu JWT_KEY>" --project backend
dotnet run --project backend
```

Para compilar en Windows conviene `dotnet build backend -p:UseAppHost=false`, porque el ejecutable nativo suele quedar bloqueado.

## Datos y cuentas de demostración

`demo/cargar-demo.sh` crea personas y empresas ficticias a través de la API real, igual que lo haría un usuario. Se puede ejecutar varias veces: lo que ya existe se omite.

```bash
bash demo/cargar-demo.sh
```

| Rol | Cuenta | Contraseña | Estado |
|---|---|---|---|
| Vecina | `ana.reunion@demo.cl` | `Reunion2026!` | Aprobada, con un caso de intermediación en curso |
| Empresa | `rrhh@reunion.cl` (Empresa Reunion Demo SpA) | `Reunion2026!` | Aprobada; puede abrir el CV ciego de Ana |
| Empresa | `rrhh@andesdemo.cl` (Andes Servicios Demo SpA) | `Demo2026!` | Aprobada |
| Vecinos | 6 perfiles aprobados, uno pendiente y uno rechazado | `Demo2026!` | Para mostrar la vitrina y la validación |
| OMIL | La definida en `ADMIN_EMAIL` | La de `ADMIN_PASSWORD` | Administrador |

Otros scripts de `demo/`:

- `bash demo/limpiar-e2e.sh` cuenta los datos que dejan las pruebas de navegador; con `--aplicar` los borra. Conviene correrlo, y después `cargar-demo.sh`, antes de cada presentación.
- `DEMO_SEED_PASSWORD='<clave de 12 o más>' DEMO_SEED_RESET=SI bash demo/cargar-seed-cv.sh` carga 30 talentos, 5 empresas y 2 cuentas OMIL. **Reemplaza los datos operativos de la base local**; conserva el administrador principal, los catálogos y las migraciones.

## Pruebas

| Nivel | Comando | Qué verifica |
|---|---|---|
| API (xUnit) | `bash tests/run-tests.sh` | Reglas de negocio, validaciones, permisos por rol y respuestas HTTP, sobre la API real con base de datos en memoria. Con `--cobertura` deja el reporte en `tests/cobertura/` |
| Base de datos | `MSYS_NO_PATHCONV=1 docker compose run --rm --no-deps --entrypoint /bin/bash db-init /scripts/tests/run-tests.sh` | Que SQL Server rechace datos inválidos (cada caso imprime `RECHAZADO`) y que la vista de la vitrina no muestre datos personales |
| Navegador (Playwright) | `bash e2e/run-e2e.sh` | Recorridos completos de vecino, empresa y OMIL, en escritorio y en un celular simulado (Pixel 7) |
| Interfaz | `cd frontend && npm ci && npm run build && npm test` | Compilación y pruebas unitarias (Vitest) |
| Carga y seguridad | `bash tests/carga/run-carga.sh` y luego `bash tests/carga/run-zap.sh` | k6 con 50 usuarios y 5.000 perfiles; ZAP pasivo a la interfaz y activo a la API. Usa un stack aislado (API en 5100, SQL en 1533) |

Cuidados al probar:

- Las pruebas de navegador crean datos en la base local. Después de correrlas, y antes de una demo, ejecutar `bash demo/limpiar-e2e.sh --aplicar` y `bash demo/cargar-demo.sh`.
- El inicio de sesión admite 10 intentos por minuto por IP. Entre dos corridas completas de E2E hay que esperar unos 60 segundos.
- Las pruebas de carga y el escaneo ZAP **nunca** se corren contra la base de la demo.

## Arquitectura

```text
Navegador ──HTTP──> frontend (nginx, React)       puerto 3000
          ──JSON + JWT──> backend (.NET 8 Web API) puerto 5000 ──EF Core──> sqlserver (SQL Server 2019)
                                                    └── volumen comprobantes_data (PDF, PNG, JPG)
db-init (sqlcmd) aplica las migraciones V1 a V27 y termina
```

La API sigue tres capas: los controladores reciben y validan la petición y revisan el rol; los servicios (`I*Service`, registrados en `Program.cs`) aplican las reglas de negocio; `ApplicationDbContext` lee y escribe en la base. Los DTO definen qué datos entran y salen, de modo que las entidades nunca se exponen.

Algunas decisiones que conviene conocer antes de tocar el código:

- La vitrina de empresas solo consulta la vista `vw_cv_ciego`, que no tiene nombre, RUN ni contacto. Si la vista cambia, hay que actualizar también `tests/ProviEmplea.Api.Tests/Soporte/ContextoPruebas.cs`, que la reproduce para las pruebas en memoria.
- Los textos libres que llegan a la vitrina pasan por `DetectorPii`, que rechaza correos, teléfonos, RUN, enlaces y el nombre del vecino.
- Las rutas del propio usuario usan `/me/` y toman la identidad del token, nunca de la URL.
- La bitácora de intermediación es de solo inserción: un trigger impide modificarla o borrarla.
- Las migraciones son scripts SQL numerados (`database/V<n>__*.sql`) e idempotentes. Una migración ya aplicada no se edita: se agrega la siguiente.

### Diagramas

Están en [`docs/diagramas/`](docs/diagramas). Cada PNG sale de su archivo HTML, un SVG con el estilo diagram-design, y es la versión que usa el informe final. Desde el 20/12 están dibujados para página carta vertical (lienzo angosto y letra más grande) y el modelo entidad-relación va en dos diagramas. Los `.mmd` son el borrador anterior en Mermaid: quedan como referencia y no tienen la regla de contacto del 17/12.

| Diagrama | Imagen | Fuente HTML | Borrador Mermaid |
|---|---|---|---|
| C4 nivel 1: contexto | [PNG](docs/diagramas/c4-contexto.png) | [HTML](docs/diagramas/c4-contexto.html) | [c4-contexto.mmd](docs/diagramas/c4-contexto.mmd) |
| C4 nivel 2: contenedores (local) | [PNG](docs/diagramas/c4-contenedores.png) | [HTML](docs/diagramas/c4-contenedores.html) | [c4-contenedores.mmd](docs/diagramas/c4-contenedores.mmd) |
| C4 nivel 3: componentes de la API | [PNG](docs/diagramas/c4-componentes-api.png) | [HTML](docs/diagramas/c4-componentes-api.html) | [c4-componentes-api.mmd](docs/diagramas/c4-componentes-api.mmd) |
| Despliegue del piloto en Azure | [PNG](docs/diagramas/despliegue-azure.png) | [HTML](docs/diagramas/despliegue-azure.html) | [despliegue-azure.mmd](docs/diagramas/despliegue-azure.mmd) |
| Despliegue objetivo en servidores municipales (IFX, sin probar) | [PNG](docs/diagramas/despliegue-municipal.png) | [HTML](docs/diagramas/despliegue-municipal.html) | [despliegue-municipal.mmd](docs/diagramas/despliegue-municipal.mmd) |
| Modelo entidad-relación 1/2: cuentas, empresas y privacidad | [PNG](docs/diagramas/mer-cuentas-privacidad.png) | [HTML](docs/diagramas/mer-cuentas-privacidad.html) | [mer.mmd](docs/diagramas/mer.mmd) |
| Modelo entidad-relación 2/2: perfil laboral e intermediación | [PNG](docs/diagramas/mer-perfil-intermediacion.png) | [HTML](docs/diagramas/mer-perfil-intermediacion.html) | [mer.mmd](docs/diagramas/mer.mmd) |
| Flujo de intermediación | [PNG](docs/diagramas/flujo-intermediacion.png) | [HTML](docs/diagramas/flujo-intermediacion.html) | [flujo-intermediacion.mmd](docs/diagramas/flujo-intermediacion.mmd) |
| Estados de una solicitud | [PNG](docs/diagramas/estados-intermediacion.png) | [HTML](docs/diagramas/estados-intermediacion.html) | [estados-intermediacion.mmd](docs/diagramas/estados-intermediacion.mmd) |

![Contenedores en local](docs/diagramas/c4-contenedores.png)

El esquema físico completo (tipos, restricciones e índices) está en las migraciones `database/V*.sql`.

## Despliegue en Azure

Solo de prueba, con datos ficticios y en modo `Staging`; la instalación final se hará en servidores de la OMIL, con la guía [instalación en un servidor municipal](docs/instalacion-servidor-municipal.md) (Windows Server 2019 e IIS, sin probar porque no hubo acceso a ese entorno). Dirección: <https://proviemplea.whiteground-2aa21a8f.southafricanorth.azurecontainerapps.io> (versión `c88691e`, publicada el 17/12/2026 con la regla de contacto de la OMIL; revisada el 17/12/2026: salud `Healthy` con base de datos disponible y textos de la regla en el frontend; el 16/12 se comprobó que HTTP redirige a HTTPS, Swagger no está publicado y la vecina recibe 403 en funciones de la OMIL). Diagrama: [despliegue-azure](docs/diagramas/despliegue-azure.png).

Usa Azure Container Apps para la API y la web, Azure SQL Database para los datos y Blob Storage privado para comprobantes y logos. Las decisiones, con su justificación y costos, están en `infra/DECISIONES.md`; el avance, en `.azure/plan.copilotmd`.

Requisitos: Azure CLI con sesión iniciada (`az login`), Docker Desktop y Git Bash.

| Paso | Comando | Qué hace |
|---|---|---|
| 1 | `bash infra/desplegar.sh comprobar` | Revisa la cuenta y genera los secretos en `infra/secretos.env` (no se versiona) |
| 2 | `bash infra/desplegar.sh simular` | Muestra los recursos que se crearían |
| 3 | `bash infra/desplegar.sh base` | Crea registro, base de datos, almacenamiento y entorno |
| 4 | `bash infra/desplegar.sh migrar` | Aplica las migraciones y crea la cuenta de la API, sin permisos de administrador |
| 5 | `bash infra/desplegar.sh apps` | Publica y despliega la API y la web |

`bash infra/desplegar.sh borrar` elimina todo el piloto. Para ahorrar crédito, la web, la API y la base se suspenden sin uso: el primer acceso puede tardar cerca de un minuto. Si la base agota la cuota gratuita del mes, queda en pausa hasta el mes siguiente.

En Azure el navegador llama a la API directamente en su propio dominio (CORS acepta solo el de la web). En local, la API responde en el puerto 5000.

## Entornos de la base de datos

| Entorno | Motor | Por qué |
|---|---|---|
| Local / desarrollo | SQL Server 2019 en Docker | Requisito municipal; comprueba la compatibilidad de cada migración |
| Piloto en Azure (prueba) | Azure SQL Database serverless, oferta gratuita (`GP_S_Gen5`, 2 vCore, 32 GB, `AutoPause`) | Costo cero, mismo motor de SQL Server; se pausa al agotar la cuota en vez de cobrar |
| Instalación final | SQL Server 2019 en los servidores de la Municipalidad | Requisito del municipio |

Límites conocidos:

- Azure SQL no es idéntico a SQL Server 2019. La base del piloto quedó en nivel de compatibilidad 170 (valor por defecto de Azure, medido el 17/12/2026) y se bajará a 150, el de SQL Server 2019, después de la reunión con la OMIL del 18/12. Las pruebas de base de datos se corren siempre sobre SQL Server 2019 local (nivel 150), que es la referencia del municipio.
- Azure SQL no admite `USE`: `database/migrate.sh` lo omite al ejecutar, sin modificar los scripts.
- La base del piloto acepta conexiones desde servicios de Azure con usuario y contraseña. Es aceptable solo con datos ficticios.
- Fuera de `Development` la API exige Blob Storage para los archivos. Para instalar en servidores municipales hay que permitir el almacenamiento local.

## Estructura del repositorio

| Carpeta | Contenido |
|---|---|
| `backend/` | Web API: `Controllers` → `Services` → `Data`, con `DTOs`, `Models` y `Validation`. Ejemplos de peticiones en los archivos `.http` |
| `database/` | Migraciones `V1` a `V27`, `migrate.sh` y pruebas de integridad en `tests/` |
| `frontend/` | Interfaz React. Cliente HTTP en `src/services/api.js`, sesión en `src/context/AuthContext.jsx`, rutas protegidas con `components/layout/PrivateRoute.jsx` |
| `tests/` | Pruebas xUnit de la API (`ProviEmplea.Api.Tests`), carga (`carga/`) y seguridad (`seguridad/`) |
| `e2e/` | Pruebas de navegador con Playwright |
| `demo/` | Carga y limpieza de datos de demostración |
| `infra/` | Infraestructura del piloto en Azure (Bicep), script de despliegue y `DECISIONES.md` |
| `docs/` | Diagramas de arquitectura, despliegue, datos y flujos (`docs/diagramas/`) |
| `docker-compose.yml` | `sqlserver` → `db-init` → `backend`, más `frontend` |

## Documentación de la API

En `Development`, Swagger documenta los 103 endpoints en <http://localhost:5000/swagger>. El mismo contrato está versionado en [`docs/api/openapi.json`](docs/api/openapi.json) (OpenAPI 3.0), así que se puede revisar sin levantar la API o importar en Postman o Insomnia. Si cambia un endpoint, hay que volver a exportarlo desde `/swagger/v1/swagger.json`. Las rutas van en minúsculas bajo `/api`:

| Grupo | Rutas principales | Rol |
|---|---|---|
| Sesión | `POST /api/auth/login`, `GET /api/auth/sesion` | Público / cualquiera con sesión |
| Vecino | `/api/vecinos/registro`, `/api/vecinos/me/perfil[/estudios\|/experiencias\|/cursos]`, `/api/vecinos/me/intermediaciones`, `/api/vecinos/me/notificaciones` | Vecino |
| Empresa | `/api/empresas/registro`, `/api/empresas/me[/usuarios]`, `/api/empresa/intermediaciones`, `/api/empresas/me/solicitudes-talento/{id}/cv-ciego` | Empresa |
| Vitrina | `GET /api/talentos`, `GET /api/talentos/{codigo}` | Empresa aprobada |
| OMIL | `/api/admin/...` (validación, corrección, estadísticas, reporte Excel, anonimizaciones), `/api/omil/intermediaciones[/{id}[/estado\|/bitacora]]` | AdminOMIL |
| Privacidad | `/api/privacidad/consentimientos`, `/api/consentimientos/me[/historial]`, `/api/usuarios/me[/exportacion\|/anonimizacion\|/contrasena]` | Titular |

Hay ejemplos listos para usar en `backend/perfil-ciego.http`, `backend/solicitudes-talento.http` y `backend/privacidad.http`.

## Privacidad y datos personales

- Registrarse exige aceptar el tratamiento de datos. Sin ese consentimiento vigente, el vecino no aparece en la vitrina y la empresa no puede buscar.
- El dato de discapacidad (Ley 21.015) es sensible: requiere un consentimiento aparte y voluntario, y sin él la vitrina no lo muestra.
- En la búsqueda la empresa nunca recibe nombre, RUN, correo ni teléfono del vecino. Compartir el contacto requiere una autorización aparte, voluntaria y revocable.
- Un caso solo se deriva a la empresa si el vecino dio esa autorización y tiene correo o teléfono. Al derivar, la empresa recibe su nombre, correo y teléfono, nunca el RUN. Así lo pidió la OMIL el 17/12, porque a una empresa no le sirve un CV con el que no puede contactar a nadie. Si el vecino no ha autorizado, al pasar su caso a En gestión recibe un aviso en la plataforma: una empresa está interesada y el proceso no avanza hasta que autorice. Si la persona no tiene clave propia, firma la autorización en la oficina y la OMIL la registra en su ficha con el respaldo del documento.
- La empresa ve el contacto solo en ese caso y mientras siga derivado, y lo ven todos sus usuarios, como confirmó la OMIL. Si el vecino retira la autorización, la empresa deja de verlo; si la vuelve a dar, la OMIL lo comparte otra vez desde el caso. El vecino recibe un aviso con el nombre de la empresa y cada consulta queda en `AuditoriaAccesoDatos`. Nada de esto se envía por correo.
- El CV ciego completo solo se entrega con el caso en gestión o derivado, y cada lectura queda auditada.
- El titular puede revisar, corregir, descargar y pedir la eliminación de sus datos desde "Privacidad y datos".
- **Los textos de la política y de los consentimientos son provisionales.** La OMIL y el área jurídica municipal deben entregar la versión final. Mientras tanto, la API se niega a arrancar en `Production`: es intencional.

Los controles de seguridad, las revisiones hechas (ZAP, revisión de código y carga) y los riesgos aceptados están en [SECURITY.md](SECURITY.md), junto con cómo reportar una vulnerabilidad.

## Solución de problemas

| Síntoma | Causa probable y solución |
|---|---|
| La API no arranca y el log menciona `Jwt:Key` | Falta `JWT_KEY` en `.env` |
| En `Production` la API se detiene al iniciar | La política de privacidad sigue marcada como provisional, o `ALLOWED_HOSTS` vale `*`. Ver [Privacidad](#privacidad-y-datos-personales) |
| Git Bash convierte `/scripts/...` en una ruta de Windows | Anteponer `MSYS_NO_PATHCONV=1` al comando `docker` |
| El login responde 429 | Se superó el límite de 10 intentos por minuto. Esperar un minuto |
| La interfaz muestra una versión antigua | Recargar sin caché (`Ctrl+Shift+R`) una vez |
| Una empresa no ve talentos | La empresa debe estar aprobada por la OMIL, y los vecinos aprobados y con consentimiento vigente |

## Estado y pendientes

Al 17/12/2026 funcionan los flujos completos de vecino, empresa y OMIL: registro y validación (también el alta presencial en la oficina), CV ciego, vitrina con filtros, solicitud de intermediación, gestión y bitácora de la OMIL, mensajes por caso, derivación con el contacto autorizado por el vecino (con aviso si falta la autorización), colocación, estadísticas, reporte Excel y derechos sobre los datos. La interfaz se adapta a celulares y los mensajes de error de la API están en español.

| Indicador (17/12/2026) | Valor |
|---|---|
| Endpoints de la API | 103, en 16 controladores |
| Migraciones | 27 (`V1` a `V27`), 25 tablas |
| Pruebas de la API (xUnit) | 378 aprobadas, ninguna fallida. Cobertura medida el 17/12 en `develop-gm`: 94,7 % de líneas, 78,7 % de ramas y 95 % de métodos |
| Pruebas de navegador (Playwright) | 109 casos; 108 aprobados en la corrida completa del 17/12. E2E-13 depende de los datos de demostración: el único talento técnico de la base local quedó colocado en la reunión del 11/12. E2E-09 puede chocar con el límite de 10 inicios de sesión por minuto y pasa al repetirla |
| Pruebas de base de datos | 75 casos rechazados por SQL Server como se espera, ninguno aceptado |

Pendientes conocidos (el detalle está en el backlog del equipo):

- Avisos por correo: no hay servidor de correo configurado, así que no se verifica por correo la cuenta de empresa ni se avisa al vecino por correo (la OMIL lo pidió el 11/12; queda como trabajo futuro). Los avisos se ven dentro de la plataforma.
- Mensajería: el vecino todavía no participa en los mensajes del caso y falta un contador global de no leídos.
- Instalación final en servidores de la OMIL: la [guía para Windows Server 2019 e IIS](docs/instalacion-servidor-municipal.md) está escrita pero sin probar, porque la municipalidad no entregó acceso a su nube privada IFX. Antes hay que permitir el almacenamiento local de archivos fuera de `Development` y confirmar el nivel de compatibilidad de SQL Server.
- No hay pipeline de integración continua: las pruebas se corren con los scripts de la sección [Pruebas](#pruebas).
- Recomendación de candidatos con IA (RF_10): fuera del alcance de esta entrega.
- Mejoras propuestas a la OMIL el 15/12: volver a la vitrina después de una colocación (oculto solo para la empresa que contrató, o con aprobación de la OMIL) y procesos de contratación abiertos por la empresa para un cupo específico. La OMIL pidió el 17/12 documentarlas para una etapa posterior.
- Textos definitivos de privacidad: los entrega la municipalidad.

## Antecedentes

ProviEmplea sigue la propuesta que hicieron Greudy Inoa, Nicol Orellana y Camila Loreto Rojo en el primer trimestre de 2026 ([GreudyInoa/proviemplea](https://github.com/GreudyInoa/proviemplea), con una copia en [Vicentezapata/proviemplea-greudy](https://github.com/Vicentezapata/proviemplea-greudy)). La municipalidad aprobó esa propuesta y pidió continuarla en su plataforma tecnológica: C# .NET y SQL Server 2019.

Se mantienen la búsqueda inversa, el CV ciego, los tres roles (vecino, empresa y OMIL) y los módulos que pidió la OMIL. Lo que cambió:

| Aspecto | Proyecto anterior | Esta versión |
|---|---|---|
| API | Node.js con Express y Sequelize | ASP.NET Core (.NET 8) con Entity Framework Core |
| Base de datos | PostgreSQL o MySQL | SQL Server 2019, con migraciones SQL versionadas e idempotentes |
| Interfaz | Portal React con Vite | Parte de ese portal, adaptado a la identidad gráfica municipal y conectado a la nueva API |
| Intermediación | La empresa solicita el contacto | La OMIL gestiona cada caso con bitácora, deriva con autorización del vecino y registra la colocación |
| Privacidad | CV ciego | La vitrina lee una vista sin datos personales. Hay consentimientos versionados, auditoría de accesos y solicitudes de exportación y anonimización |
| Despliegue | Vercel, Render y Clever Cloud | Docker Compose en local y Azure Container Apps para el piloto |

## Equipo y cliente

Grupo 7, Sección 51, Taller de Integración Profesional del Instituto Profesional San Sebastián. Docente guía: Juan Manuel Martínez Morales.

| Integrante | Foco principal |
|---|---|
| Gonzalo Meneses González | Backend, base de datos, pruebas, infraestructura e integración |
| David Sánchez Román | Interfaz web, privacidad, intermediación de la OMIL y despliegue en Azure |
| Franco Vásquez Fuentes | Documentación y actas de las reuniones con la OMIL |

Cliente: Departamento de Empleo (OMIL) de la Municipalidad de Providencia. Sus contrapartes son Solange Montaldo Romero, jefa del departamento, y Cecilia Ahumada Vásquez, del Programa Inclusión.
