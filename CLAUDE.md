# ProviEmplea

Portal de empleo inverso y currículum ciego para la OMIL de Providencia.
Backend .NET 8 (ASP.NET Core + EF Core) · SQL Server 2019 (requisito del municipio; no usar funciones exclusivas de 2022) · frontend React/Vite (aún sin código) · Docker Compose.

## Estructura
- `backend/`: API (`ProviEmplea.Api.csproj`). `Controllers/` → `Services/` (lógica, interfaz `I*Service` registrada en `Program.cs`) → `Data/ApplicationDbContext.cs`; `DTOs/` (contratos de entrada/salida, nunca exponer PII), `Models/` (entidades).
- `database/`: migraciones `V<n>__<nombre>.sql`, `migrate.sh` (las aplica), `tests/` (pruebas de integridad).
- `docker-compose.yml`: `sqlserver` → `db-init` (migraciones) → `backend`; `frontend` es nginx vacío.
- `tests/ProviEmplea.Api.Tests/`: xUnit. `Validation/` y `Services/` (unitarias, EF InMemory), `Api/` (HTTP real con `WebApplicationFactory`), `Soporte/` (helpers). Toda regla nueva de negocio o validación lleva su prueba aquí.

## Comandos
Entorno Windows con Git Bash. **Antepón `MSYS_NO_PATHCONV=1` a todo `docker exec` / `docker compose run` que reciba rutas Linux**, si no Git Bash las convierte a rutas de Windows.

- Levantar: `docker compose up -d --build` (requiere `.env`; copiar de `.env.example`).
- Perfil: `ASPNETCORE_ENVIRONMENT=Production docker compose up -d backend`.
- Health: `curl localhost:5000/api/health` · Swagger (solo Development): `localhost:5000/swagger`.
- Pruebas de BD: `MSYS_NO_PATHCONV=1 docker compose run --rm --no-deps --entrypoint /bin/bash db-init /scripts/tests/run-tests.sh`
- Pruebas de la API: `bash tests/run-tests.sh` (corre en contenedor `dotnet/sdk:8.0`; en local solo hay SDK/runtime .NET 10).
- Datos de demo: `bash demo/cargar-demo.sh` (usa la API real; idempotente; contraseña de usuarios demo `Demo2026!`; espera 60 s si choca con el límite de login).
- Build local: `dotnet build backend -p:UseAppHost=false` (sin ese flag falla por bloqueo de archivo del apphost).
- Puertos: API 5000→8080 · frontend 3000 · SQL Server 1433 (`localhost,1433`, usuario `sa`, Trust server certificate).

## Base de datos
- Nunca edites una migración ya aplicada; crea `V<n+1>__*.sql`, idempotente (`IF OBJECT_ID(...) IS NULL`).
- Las versiones aplicadas están en `dbo.__SchemaVersions`.
- Si una restricción nueva cambia lo aceptado o rechazado, actualiza `database/tests/` (cada violación debe imprimir `RECHAZADO`).
- Borrar un usuario con postulaciones está bloqueado por diseño actual (FK NO ACTION en Postulaciones).

## Configuración
- Orden: `appsettings.json` → `appsettings.{Env}.json` → user-secrets (solo Development) → variables de entorno (`ConnectionStrings__DefaultConnection`).
- Ningún `appsettings*.json` define cadena de conexión ni claves. En Docker vienen del compose; en local fuera de Docker, de `dotnet user-secrets` (ver README).
- La contraseña de SA estuvo versionada en `appsettings.Development.json` (commits iniciales, ya en `origin`): considerarla comprometida.
- Secretos solo en `.env` (ignorado por git). No agregues contraseñas a archivos versionados.
- Comprobantes de residencia: `Almacenamiento:RutaComprobantes`. En Docker van al volumen `comprobantes_data` (`/app/uploads`); en local a `backend/uploads/` (ignorado). El backend corre como usuario `app`, no root.
- Las rutas de la API van en minúsculas (`/api/vecinos/registro`).
- **Autenticación JWT:** `POST /api/auth/login`. Clave en `JWT_KEY` (`.env`) → `Jwt__Key`; sin ella la API no arranca. Claims cortos: `sub` (id) y `role` (`Vecino`/`Empresa`/`AdminOMIL`), sin PII. Login limitado a 10 intentos/min por IP.
- Endpoints del propio usuario usan `/me/` y toman el id del token (`User.Id()`), nunca de la URL. Protegerlos con `[Authorize(Roles = Roles.X)]`.
- Textos libres que llegan a la vitrina pasan por `DetectorPii` (correo, teléfono, RUN, URL, nombre del vecino).
- **Panel OMIL** (`/api/admin/...`, rol `AdminOMIL`): aprobar/rechazar vecinos y empresas (rechazo exige motivo ≥ 10 caracteres), ver comprobantes. Cada decisión queda en `ValidacionesCuenta`. El primer admin se crea al iniciar desde `ADMIN_EMAIL`/`ADMIN_PASSWORD`/`ADMIN_RUN` en `.env` (`InicializadorAdmin`).
- **Vitrina** (`GET /api/talentos`): solo vecinos `Aprobada` (filtro en la vista, V11) y solo usuarios de empresas `Aprobada` (se revisa en BD, no en el token). Consulta exclusivamente `vw_cv_ciego` vía `Vitrina` (entidad sin clave). Columnas de texto de la vista en `Latin1_General_CI_AI` (búsqueda sin tildes).
- **Si cambia `vw_cv_ciego`**, actualizar también `tests/.../Soporte/ContextoPruebas.cs`, que la reproduce para EF InMemory.
- Pruebas de BD: usar correos `@*.invalid` y cortar con `ACEPTADO` si los datos de prueba no se crean (los datos de demo pueden chocar).
- Probar con `curl` en Git Bash: escapar tildes en JSON (`Inglés`); Git Bash no envía UTF-8.

## Git
- `main` protegida. Trabajo en `develop-gm`; no hacer commit en `develop` ni `main` sin pedirlo.
- **Un commit por cambio y por carpeta** (`database/`, `backend/`, `.claude/`, raíz…). No agrupar cambios no relacionados; si un diff mezcla varios, dividirlo antes de commitear.
- Mensaje en español, Conventional Commits: `<tipo>(<ámbito opcional>): <descripción>`.
  - Tipos: `feat`, `fix`, `docs`, `style`, `refactor`, `test`, `chore`.
  - Título: imperativo ("agregar", "corregir"; nunca "agregado"/"corrigiendo"), máximo 50 caracteres, sin punto final.
  - Cuerpo solo si el cambio es complejo: línea en blanco tras el título, explica el porqué y el impacto (no el cómo), máximo 72 caracteres por línea.
  - Ámbitos usados: `db`, `backend`, `infra`, `agents`.
  - **Nunca** agregar a Claude como autor ni coautor (sin `Co-Authored-By`). Si Claude participó en el código, cerrar el mensaje con la línea `Desarrollado con apoyo de Claude bajo dirección y revisión del autor.`

## Pendientes técnicos (recordar al usuario al tocar el tema)
- **Login sin tarjeta en Trello:** se implementó en PB_09 (decisión del usuario); falta crear su tarjeta para trazabilidad.
- **Sin cierre de sesión ni renovación de token:** el token dura 60 min; logout/refresh/revocación quedan para más adelante.
- **Ley 21.015 es dato sensible (salud):** la vitrina la expone como filtro (RF_04); confirmar con la OMIL que el vecino consiente mostrarla.
- **Empresas sin verificación por correo (RF_03):** no hay SMTP; cualquiera podría registrar una empresa con un dominio ajeno. Hoy la OMIL valida la empresa (PB_13). Falta el enlace de verificación por correo.
- **Contraseña inicial de reclutadores:** la define el administrador; falta endpoint para cambiar contraseña.
- **Datos de prueba en la BD local:** vecinos 26 y 27 (`Clave2026!`, el usuario pidió conservarlos como evidencia) y Andes SpA (`admin@andes.cl`, aprobada directo en BD antes de PB_13) conviven con los datos de `demo/cargar-demo.sh`.
- **Re-subir comprobante:** un vecino rechazado no puede cargar un comprobante nuevo; hoy debe acudir a la OMIL.

## Agentes del proyecto
- `db-validator`: migraciones + pruebas de BD, devuelve resumen.
- `docker-verifier`: stack, contenedores y endpoints, devuelve resumen.
