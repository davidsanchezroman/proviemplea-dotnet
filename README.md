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

## Preparación para Azure

El backend permite configurar Azure Blob Storage mediante identidad administrada. Antes
de producción, hay que asignar a la identidad del Container App el rol **Storage Blob
Data Contributor** sobre una cuenta/contenedor privado y definir:

- `Almacenamiento__Proveedor=AzureBlob`
- `Almacenamiento__BlobServiceUri=https://<cuenta>.blob.core.windows.net`
- `Almacenamiento__BlobContenedor=<contenedor-en-minúsculas>`
- `Cors__AllowedOrigins__0=https://<dominio-del-frontend>`
- `ASPNETCORE_ENVIRONMENT=Production`

La cadena de conexión y `Jwt__Key` deben configurarse como secretos de Azure. En
Production, el backend no permite almacenamiento local ni orígenes CORS HTTP.
El frontend actual es solo una plantilla y debe implementarse antes de publicar el portal.

Las migraciones se empaquetan en `database/Dockerfile`, por lo que la misma imagen puede
ejecutarse como tarea controlada en Azure antes de actualizar la API. Para una base
preaprovisionada, la tarea debe recibir `DB_HOST`, `DB_NAME`, `DB_USER` y `DB_PASSWORD`
desde secretos, y `DB_CREATE_IF_MISSING=false`. La verificación del motor y de la
autenticación de base de datos queda pendiente de la aprobación municipal sobre SQL Server
2019 frente a Azure SQL Database. No ejecutar esta tarea en producción hasta validar las
migraciones y contar con respaldo recuperable.

## Estructura

| Carpeta | Contenido |
|---|---|
| `backend/` | Web API: `Controllers` → `Services` → `Data`, con `DTOs` y `Models` |
| `database/` | Migraciones `V<n>__*.sql`, `migrate.sh` y pruebas de integridad |
| `tests/` | Proyecto de pruebas xUnit de la API |
