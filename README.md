# proviemplea-dotnet
Portal de empleo inverso y currículum ciego para la OMIL de Providencia.

Backend .NET 8 (ASP.NET Core + EF Core) · SQL Server 2019 · Docker Compose.

## Puesta en marcha

Requisitos: Docker Desktop y Git Bash (en Windows).

1. Crear el archivo de entorno a partir de la plantilla (`.env` no se versiona):
   ```bash
   cp .env.example .env
   ```
2. Editar `.env` y definir valores propios:
   - `MSSQL_SA_PASSWORD`: contraseña de SQL Server (mínimo 8 caracteres, con mayúsculas, minúsculas, números y símbolos).
   - `JWT_KEY`: clave para firmar los tokens de login. **Cada integrante genera la suya**, no se comparte:
     ```bash
     openssl rand -base64 48
     ```
     Sin esta clave el backend no arranca.
   - `ADMIN_EMAIL`, `ADMIN_PASSWORD`, `ADMIN_RUN`, `ADMIN_NOMBRE`: primer administrador OMIL, que se crea al iniciar
     la API si el correo no existe. Contraseña de al menos 12 caracteres y RUN con dígito verificador válido.
     Sin él nadie puede aprobar cuentas.
3. Levantar el stack (aplica las migraciones de la BD automáticamente):
   ```bash
   docker compose up -d --build
   ```
4. Verificar:
   - API: `curl localhost:5000/api/health` → `"status":"Healthy"`
   - Swagger: <http://localhost:5000/swagger> (botón **Authorize** para endpoints con login)
5. (Opcional) Cargar datos de demostración: 8 vecinos y 2 empresas ficticias, contraseña `Demo2026!`.
   Usa la API real y se puede ejecutar varias veces:
   ```bash
   bash demo/cargar-demo.sh
   ```

## Ejecutar el backend fuera de Docker (opcional)

Con la BD del stack arriba, guarda tus secretos con `dotnet user-secrets`. Quedan en tu perfil de
usuario, fuera del repo; **nunca** pongas contraseñas en `appsettings*.json`.

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost,1433;Database=ProviEmpleaDB;User Id=sa;Password=<tu MSSQL_SA_PASSWORD>;TrustServerCertificate=true;" --project backend
dotnet user-secrets set "Jwt:Key" "<tu JWT_KEY>" --project backend
dotnet run --project backend
```

## Pruebas

```bash
# Pruebas de la API (xUnit, en contenedor .NET 8)
bash tests/run-tests.sh

# Pruebas de integridad de la base de datos
MSYS_NO_PATHCONV=1 docker compose run --rm --no-deps --entrypoint /bin/bash db-init /scripts/tests/run-tests.sh
```

## Antecedentes del perfil

Con un token de vecino y un perfil profesional creado, los estudios y las experiencias se administran
como registros independientes mediante `GET`/`POST /api/vecinos/me/perfil/estudios` y
`GET`/`POST /api/vecinos/me/perfil/experiencias`. Para editar o eliminar un registro, usar
`PUT`/`DELETE` en la misma ruta agregando `/{id}`. Los períodos usan fechas `YYYY-MM-DD` y permiten
marcar estudios o trabajos vigentes. La vitrina anónima expone cargos, títulos y años, pero no
descripciones libres ni nombres de empresas o instituciones.

## Estructura

| Carpeta | Contenido |
|---|---|
| `backend/` | Web API: `Controllers` → `Services` → `Data`, con `DTOs` y `Models` |
| `database/` | Migraciones `V<n>__*.sql`, `migrate.sh` y pruebas de integridad |
| `tests/` | Proyecto de pruebas xUnit de la API |
