# ProviEmplea

Portal de empleo inverso con currículum ciego para la Oficina Municipal de Intermediación Laboral (OMIL) de Providencia. Los vecinos publican un perfil profesional sin datos que los identifiquen, las empresas buscan talento por competencias y la OMIL valida cuentas e intermedia cada contacto.

Proyecto del Taller de Integración Profesional (IPSS, Grupo 7, Sección 51).

| Capa | Tecnología |
|---|---|
| Interfaz web | React 19, Vite 8, Tailwind 3, servida con nginx sin root |
| API | ASP.NET Core (.NET 8), Entity Framework Core, JWT |
| Base de datos | SQL Server 2019 (requisito municipal; no se usan funciones exclusivas de 2022) |
| Ejecución | Docker Compose |
| Pruebas | xUnit con cobertura (coverlet), pruebas T-SQL, Playwright (escritorio y móvil), k6 y OWASP ZAP |

## Contenido

1. [Requisitos](#requisitos)
2. [Instalación y puesta en marcha](#instalación-y-puesta-en-marcha)
3. [Datos y cuentas de demostración](#datos-y-cuentas-de-demostración)
4. [Pruebas](#pruebas)
5. [Arquitectura](#arquitectura)
6. [Estructura del repositorio](#estructura-del-repositorio)
7. [Documentación de la API](#documentación-de-la-api)
8. [Privacidad y datos personales](#privacidad-y-datos-personales)
9. [Solución de problemas](#solución-de-problemas)
10. [Estado y pendientes](#estado-y-pendientes)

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

Los diagramas C4 (niveles 1 a 3), el modelo entidad-relación y el esquema físico están en el informe final del proyecto.

## Despliegue en Azure

Solo de prueba, con datos ficticios y en modo `Staging`; la instalación final se hará en servidores de la OMIL. Usa Azure Container Apps para la API y la web, Azure SQL Database para los datos y Blob Storage privado para comprobantes y logos. Las decisiones, con su justificación y costos, están en `infra/DECISIONES.md`; el avance, en `.azure/plan.copilotmd`.

Requisitos: Azure CLI con sesión iniciada (`az login`), Docker Desktop y Git Bash.

| Paso | Comando | Qué hace |
|---|---|---|
| 1 | `bash infra/desplegar.sh comprobar` | Revisa la cuenta y genera los secretos en `infra/secretos.env` (no se versiona) |
| 2 | `bash infra/desplegar.sh simular` | Muestra los recursos que se crearían |
| 3 | `bash infra/desplegar.sh base` | Crea registro, base de datos, almacenamiento y entorno |
| 4 | `bash infra/desplegar.sh migrar` | Aplica las migraciones y crea la cuenta de la API, sin permisos de administrador |
| 5 | `bash infra/desplegar.sh apps` | Publica y despliega la API y la web |

`bash infra/desplegar.sh borrar` elimina todo el piloto. Para ahorrar crédito, la web, la API y la base se suspenden sin uso: el primer acceso puede tardar cerca de un minuto. Si la base agota la cuota gratuita del mes, queda en pausa hasta el mes siguiente.

## Estructura del repositorio

| Carpeta | Contenido |
|---|---|
| `backend/` | Web API: `Controllers` → `Services` → `Data`, con `DTOs`, `Models` y `Validation`. Ejemplos de peticiones en los archivos `.http` |
| `database/` | Migraciones `V1` a `V27`, `migrate.sh` y pruebas de integridad en `tests/` |
| `frontend/` | Interfaz React. Cliente HTTP en `src/services/api.js`, sesión en `src/context/AuthContext.jsx`, rutas protegidas con `components/layout/PrivateRoute.jsx` |
| `tests/` | Pruebas xUnit de la API (`ProviEmplea.Api.Tests`), carga (`carga/`) y seguridad (`seguridad/`) |
| `e2e/` | Pruebas de navegador con Playwright |
| `demo/` | Carga y limpieza de datos de demostración |
| `infra/` | Infraestructura del piloto en Azure (Bicep) y script de despliegue |
| `docker-compose.yml` | `sqlserver` → `db-init` → `backend`, más `frontend` |

## Documentación de la API

En `Development`, Swagger documenta los 103 endpoints en <http://localhost:5000/swagger>. Las rutas van en minúsculas bajo `/api`:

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
- En la búsqueda la empresa nunca recibe nombre, RUN, correo ni teléfono del vecino. Al derivar un caso, la OMIL puede compartir nombre, correo y teléfono (nunca el RUN) si el vecino dio esa autorización aparte, voluntaria y revocable. También puede compartirlo después, en un caso ya derivado. Si la persona no tiene clave propia, firma la autorización en la oficina y la OMIL la registra en su ficha con el respaldo del documento. La empresa los ve solo en ese caso y mientras siga derivado; el vecino recibe un aviso y cada consulta queda en `AuditoriaAccesoDatos`. No se envían por correo.
- El CV ciego completo solo se entrega con el caso en gestión o derivado, y cada lectura queda auditada.
- El titular puede revisar, corregir, descargar y pedir la eliminación de sus datos desde "Privacidad y datos".
- **Los textos de la política y de los consentimientos son provisionales.** La OMIL y el área jurídica municipal deben entregar la versión final. Mientras tanto, la API se niega a arrancar en `Production`: es intencional.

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

Al 10/12/2026 funcionan los flujos completos de vecino, empresa y OMIL: registro y validación, CV ciego, vitrina con filtros, solicitud de intermediación, gestión y bitácora de la OMIL, mensajes por caso, colocación, estadísticas, reporte Excel y derechos sobre los datos. La interfaz también se adapta a celulares.

Pendientes conocidos (el detalle está en el backlog del equipo):

- Verificación por correo de la cuenta de empresa: no hay servidor de correo configurado.
- Mensajería: el vecino todavía no participa en los mensajes del caso y falta un contador global de no leídos.
- Despliegue en Azure: infraestructura en `infra/`; entorno de prueba publicado el 12/12/2026. La instalación final será en servidores de la OMIL y requiere permitir almacenamiento local de archivos fuera de `Development`. No hay pipeline de integración continua.
- Recomendación de candidatos con IA (RF_10): fuera del alcance de esta entrega.
- Textos definitivos de privacidad: los entrega la municipalidad.
