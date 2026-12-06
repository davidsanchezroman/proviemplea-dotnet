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
6. (Para probar el CV ciego universal) Cargar 30 talentos, 5 empresas y 2 cuentas OMIL ficticias:
   ```bash
   DEMO_SEED_PASSWORD='UnaClaveDePruebaDeAlMenos12' DEMO_SEED_RESET=SI bash demo/cargar-seed-cv.sh
   ```
   Requiere el stack iniciado y `.env` configurado. Reemplaza los datos operativos existentes de la BD local
   (cuentas, perfiles, empresas, postulaciones y auditorías), conserva el administrador OMIL principal,
   los catálogos y las migraciones. Deja los talentos y empresas aprobados, y marca seis perfiles con
   consentimiento explícito de inclusión. Todas las cuentas demo creadas comparten la contraseña indicada.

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

Con un token de vecino y un perfil profesional creado, se administran estudios, experiencias y cursos
mediante las rutas `/api/vecinos/me/perfil/estudios`, `/experiencias` y `/cursos`. Cada recurso admite
`GET`/`POST` en la colección y `PUT`/`DELETE` agregando `/{id}`. El perfil principal acepta el resumen
laboral e idiomas como nombre y nivel. Los períodos de estudios y trabajos usan fechas `YYYY-MM-DD`.

La vista ciega muestra el código de talento, resumen laboral, experiencia con empresa, cargo, años y
descripción, formación con nivel y año de egreso (carrera solo para estudios técnicos/universitarios,
sin institución), cursos, conocimientos e idiomas con nivel. El portafolio es opcional; la marca Ley
21.015 solo se muestra con consentimiento explícito vigente. No se carga ni analiza el CV original.
Las solicitudes de ejemplo están en [backend/perfil-ciego.http](backend/perfil-ciego.http) y
[backend/solicitudes-talento.http](backend/solicitudes-talento.http).

## Solicitudes e intermediación OMIL

La empresa puede registrar solicitudes compatibles con el flujo anterior en
`POST /api/empresas/me/solicitudes-talento`, o crear solicitudes de intermediación con cargo y mensaje
por talento en `POST /api/empresa/intermediaciones`; ambas rutas bloquean duplicados activos por
empresa y talento. La empresa lista sus solicitudes en `GET /api/empresa/intermediaciones` sin PII.
OMIL gestiona la bandeja paginada y sus KPIs en `GET /api/omil/intermediaciones`, revisa el caso
completo en `GET /api/omil/intermediaciones/{id}`, cambia estados mediante
`PATCH /api/omil/intermediaciones/{id}/estado` y agrega eventos cronológicos con
`POST /api/omil/intermediaciones/{id}/bitacora`. La lectura del detalle OMIL registra cada acceso a
PII. La autorización compatible `PATCH /api/admin/solicitudes-talento/{id}/autorizar` ahora inicia
la gestión OMIL; la empresa conserva acceso exclusivamente al CV ciego mediante
`GET /api/empresas/me/solicitudes-talento/{id}/cv-ciego`. La API no entrega nombre, RUN, correo ni
teléfono del talento a empresas.

## Privacidad y derechos del titular

V13 registra el historial versionado de consentimientos, eventos de acceso a datos y solicitudes de anonimización.
Las altas de vecinos, representantes de empresa y reclutadores requieren aceptar el consentimiento general; el
consentimiento sobre inclusión laboral es independiente y opcional. Si se revoca el consentimiento general, el
perfil deja de aparecer en la vitrina; si se revoca el de inclusión, se elimina el indicador sensible guardado.

La API documenta las declaraciones vigentes en `GET /api/privacidad/consentimientos`. Los titulares autenticados
pueden consultar su estado y el historial de textos aceptados en `/api/consentimientos/me` y
`/api/consentimientos/me/historial`, modificar sus decisiones, consultar o rectificar sus datos en
`/api/usuarios/me`, exportarlos en `/api/usuarios/me/exportacion` y solicitar anonimización en
`/api/usuarios/me/anonimizacion`. OMIL revisa y resuelve solicitudes desde `/api/admin/anonimizaciones`.
Los ejemplos completos están en [backend/privacidad.http](backend/privacidad.http).

**La política, URL y textos configurados son provisionales y no constituyen aprobación jurídica.** Antes de operar
en producción, la OMIL debe entregar la versión final y el área jurídica municipal debe revisarla; la API bloquea
el inicio en `Production` mientras siga marcada como provisional. La retención automática también está
deshabilitada hasta que se definan los plazos institucionales. Las cuentas antiguas sin aceptación registrada no
se presumen consentidas y no aparecen en la vitrina hasta que otorguen su consentimiento.

## Estructura

| Carpeta | Contenido |
|---|---|
| `backend/` | Web API: `Controllers` → `Services` → `Data`, con `DTOs` y `Models` |
| `database/` | Migraciones `V<n>__*.sql`, `migrate.sh` y pruebas de integridad |
| `tests/` | Proyecto de pruebas xUnit de la API |
