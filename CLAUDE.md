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
- Build local: `dotnet build backend -p:UseAppHost=false` (sin ese flag falla por bloqueo de archivo del apphost).
- Puertos: API 5000→8080 · frontend 3000 · SQL Server 1433 (`localhost,1433`, usuario `sa`, Trust server certificate).

## Base de datos
- Nunca edites una migración ya aplicada; crea `V<n+1>__*.sql`, idempotente (`IF OBJECT_ID(...) IS NULL`).
- Las versiones aplicadas están en `dbo.__SchemaVersions`.
- Si una restricción nueva cambia lo aceptado o rechazado, actualiza `database/tests/` (cada violación debe imprimir `RECHAZADO`).
- Borrar un usuario con postulaciones está bloqueado por diseño actual (FK NO ACTION en Postulaciones).

## Configuración
- Orden: `appsettings.json` → `appsettings.{Env}.json` → variables de entorno (`ConnectionStrings__DefaultConnection`).
- En Docker la cadena de conexión viene del compose; en Production `appsettings` no define ninguna.
- Secretos solo en `.env` (ignorado por git). No agregues contraseñas a archivos versionados.
- Comprobantes de residencia: `Almacenamiento:RutaComprobantes`. En Docker van al volumen `comprobantes_data` (`/app/uploads`); en local a `backend/uploads/` (ignorado). El backend corre como usuario `app`, no root.
- Las rutas de la API van en minúsculas (`/api/vecinos/registro`).

## Git
- `main` protegida. Trabajo en `develop-gm`; no hacer commit en `develop` ni `main` sin pedirlo.
- **Un commit por cambio y por carpeta** (`database/`, `backend/`, `.claude/`, raíz…). No agrupar cambios no relacionados; si un diff mezcla varios, dividirlo antes de commitear.
- Mensaje en español, Conventional Commits: `<tipo>(<ámbito opcional>): <descripción>`.
  - Tipos: `feat`, `fix`, `docs`, `style`, `refactor`, `test`, `chore`.
  - Título: imperativo ("agregar", "corregir"; nunca "agregado"/"corrigiendo"), máximo 50 caracteres, sin punto final.
  - Cuerpo solo si el cambio es complejo: línea en blanco tras el título, explica el porqué y el impacto (no el cómo), máximo 72 caracteres por línea.
  - Ámbitos usados: `db`, `backend`, `infra`, `agents`.
  - **Nunca** agregar a Claude como autor ni coautor (sin `Co-Authored-By`). Si Claude participó, cerrar el mensaje con la línea `Revisión de código con apoyo de Claude.`

## Pendientes técnicos (recordar al usuario al tocar el tema)
- **Vitrina solo con cuentas aprobadas:** `vw_cv_ciego` muestra vecinos `Activo = 1` aunque estén `Pendiente`. Al implementar la aprobación OMIL (PB_13) filtrar por `EstadoValidacion = 'Aprobada'` en una nueva migración y ajustar `database/tests/03_cv_ciego.sql`. El usuario pidió esperar.
- **Login/autenticación:** aún no existe; el registro solo crea la cuenta.

## Agentes del proyecto
- `db-validator`: migraciones + pruebas de BD, devuelve resumen.
- `docker-verifier`: stack, contenedores y endpoints, devuelve resumen.
