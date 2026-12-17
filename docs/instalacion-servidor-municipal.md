# Instalación en un servidor municipal (Windows Server 2019 e IIS)

> **Guía no probada en un IIS real.** La Ficha VcM pide alojar ProviEmplea en la nube privada IFX de la municipalidad, con Windows Server 2019 e IIS. Hasta el 16/12/2026 no se entregó acceso a ese entorno ni a uno de pruebas (QAS), así que esta guía se escribió a partir del código y de la configuración que sí se probó en Docker y en el piloto de Azure. Debe validarla TI municipal en un servidor de pruebas antes de usarla en producción.

Diagrama de la arquitectura objetivo: [despliegue-municipal](diagramas/despliegue-municipal.png).

## Qué se instala

| Pieza | En el servidor | Equivalente probado |
|---|---|---|
| Base de datos | SQL Server 2019, base `ProviEmpleaDB` | Contenedor `sqlserver` y Azure SQL |
| API | ASP.NET Core 8 en IIS (sitio `ProviEmpleaApi`, solo en `localhost`) | Contenedor `backend` |
| Interfaz | Archivos estáticos de React en IIS (sitio `ProviEmplea`, HTTPS público) | Contenedor `frontend` con nginx |

El sitio público sirve la interfaz y reenvía `/api/` a la API. El navegador ve un solo dominio, como en la rama de la demo con nginx.

## Antes de empezar: bloqueos conocidos

Hay dos condiciones que impiden que la API arranque en producción. Son intencionales y deben resolverse antes de instalar:

1. **Almacenamiento de comprobantes.** Fuera de `Development`, la API solo acepta `Almacenamiento__Proveedor=AzureBlob` (`backend/Program.cs`). En un servidor municipal sin Azure hay que habilitar el proveedor `Local` para producción, con una carpeta fuera del sitio web y permisos solo para la API. Es un cambio pequeño en `Program.cs`, pendiente y sin hacer.
2. **Política de privacidad definitiva.** En `Production` la API exige `Privacidad__EsProvisional=false` y una versión, una URL y textos aprobados por la OMIL y el área jurídica. Los de `appsettings.json` son muestras.

Además, la API no arranca si falta `Jwt__Key`, si `AllowedHosts` es `*` o si `Cors__AllowedOrigins` no es una dirección `https://`.

## Requisitos del servidor

- Windows Server 2019 con IIS 10 y el rol de servidor web.
- [ASP.NET Core 8 Hosting Bundle](https://dotnet.microsoft.com/download/dotnet/8.0), instalado **después** de IIS (si se instala antes, hay que repararlo).
- Módulos de IIS [URL Rewrite](https://www.iis.net/downloads/microsoft/url-rewrite) y [Application Request Routing (ARR)](https://www.iis.net/downloads/microsoft/application-request-routing). En ARR, activar el proxy: *Server Proxy Settings → Enable proxy*.
- SQL Server 2019 con `sqlcmd`. La base debe quedar en nivel de compatibilidad 150; el código no usa funciones exclusivas de SQL Server 2022.
- Un certificado TLS para el dominio público.

Para compilar (en el servidor o en otro equipo): .NET 8 SDK y Node 22.

## 1. Base de datos

Crear la base y aplicar las migraciones `database/V*.sql` en orden. En Docker lo hace `database/migrate.sh`; en Windows, este PowerShell hace lo mismo (ejecutar desde la raíz del repositorio con una cuenta administradora de SQL Server):

```powershell
$servidor = "localhost"; $base = "ProviEmpleaDB"
sqlcmd -S $servidor -E -b -Q "IF DB_ID(N'$base') IS NULL CREATE DATABASE [$base];"
sqlcmd -S $servidor -E -b -d $base -Q "IF OBJECT_ID('dbo.__SchemaVersions','U') IS NULL CREATE TABLE dbo.__SchemaVersions (Version NVARCHAR(100) PRIMARY KEY, AplicadoEn DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());"

Get-ChildItem database\V*__*.sql |
  Sort-Object { [int]($_.BaseName -replace '^V(\d+)__.*', '$1') } |
  ForEach-Object {
    $version = $_.BaseName
    $ya = sqlcmd -S $servidor -E -b -d $base -h -1 -W -Q "SET NOCOUNT ON; SELECT COUNT(*) FROM dbo.__SchemaVersions WHERE Version = N'$version';"
    if ($ya.Trim() -eq "0") {
      Write-Host "Aplicando $version"
      sqlcmd -S $servidor -E -b -d $base -i $_.FullName
      if ($LASTEXITCODE -ne 0) { throw "Falló $version" }
      sqlcmd -S $servidor -E -b -d $base -Q "INSERT dbo.__SchemaVersions(Version) VALUES (N'$version');"
    }
  }
```

El orden es numérico (V2 antes que V10). Cada migración es idempotente, así que repetir el proceso no duplica nada.

Después, crear una cuenta propia para la API, sin permisos de administración (nunca `sa`):

```sql
CREATE LOGIN proviemplea_api WITH PASSWORD = '<clave larga generada>';
USE ProviEmpleaDB;
CREATE USER proviemplea_api FOR LOGIN proviemplea_api;
ALTER ROLE db_datareader ADD MEMBER proviemplea_api;
ALTER ROLE db_datawriter ADD MEMBER proviemplea_api;
```

## 2. API

Compilar y copiar:

```powershell
dotnet publish backend -c Release -o C:\inetpub\proviemplea-api
```

En IIS:

1. Crear el grupo de aplicaciones `ProviEmpleaApi` con *.NET CLR version = No Managed Code*.
2. Crear el sitio `ProviEmpleaApi` apuntando a `C:\inetpub\proviemplea-api`, enlazado solo a `localhost` en un puerto interno (por ejemplo `5080`). No debe quedar expuesto hacia afuera.
3. Definir las variables de entorno del grupo de aplicaciones. Con `appcmd` quedan en `applicationHost.config`, fuera de la carpeta publicada:

```powershell
$appcmd = "$env:windir\system32\inetsrv\appcmd.exe"
function Set-VariableApi($nombre, $valor) {
  & $appcmd set config -section:system.applicationHost/applicationPools "/+`"[name='ProviEmpleaApi'].environmentVariables.[name='$nombre',value='$valor']`"" /commit:apphost
}
Set-VariableApi "ASPNETCORE_ENVIRONMENT" "Production"
Set-VariableApi "ConnectionStrings__DefaultConnection" "Server=localhost;Database=ProviEmpleaDB;User Id=proviemplea_api;Password=<clave>;TrustServerCertificate=true;"
Set-VariableApi "Jwt__Key" "<48 bytes aleatorios en base64>"
Set-VariableApi "AllowedHosts" "<dominio público>"
Set-VariableApi "Cors__AllowedOrigins__0" "https://<dominio público>"
Set-VariableApi "ASPNETCORE_FORWARDEDHEADERS_ENABLED" "true"
```

| Variable | Para qué |
|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production`: sin Swagger, con HSTS y con todas las validaciones de arranque |
| `ConnectionStrings__DefaultConnection` | Cuenta `proviemplea_api` del paso 1 |
| `Jwt__Key` | Clave para firmar las sesiones; mínimo 32 bytes. Si cambia, se cierran todas las sesiones |
| `AllowedHosts` | El dominio público, sin `*` |
| `Cors__AllowedOrigins__0` | El origen público con `https://` |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | Detrás del proxy, para que el límite de 10 inicios de sesión por minuto cuente la IP real de cada persona y no la del proxy |
| `Privacidad__EsProvisional`, `Privacidad__Version`, `Privacidad__UrlPolitica`, `Privacidad__TextoConsentimiento*` | Política definitiva (ver bloqueos) |
| `Almacenamiento__Proveedor`, `Almacenamiento__RutaComprobantes` | Carpeta de comprobantes y logos (ver bloqueos). Dar permiso de escritura solo a `IIS AppPool\ProviEmpleaApi` |
| `AdminInicial__Email`, `AdminInicial__Password`, `AdminInicial__Run`, `AdminInicial__NombreCompleto` | Opcional: crea la primera cuenta de la OMIL al iniciar. Quitar las variables después del primer arranque |

Comprobar desde el mismo servidor: `curl http://localhost:5080/api/health` debe responder `Healthy` con `baseDeDatosDisponible: true`. Si la API no arranca, el motivo queda en el Visor de eventos (*Application*, origen *IIS AspNetCore Module V2*).

## 3. Interfaz

Compilar con la API en el mismo dominio:

```powershell
cd frontend
npm ci
$env:VITE_API_URL = "/api"; npm run build
Copy-Item dist\* C:\inetpub\proviemplea -Recurse
```

Crear el sitio `ProviEmplea` apuntando a `C:\inetpub\proviemplea`, con enlace HTTPS al dominio público y el certificado. Agregar en esa carpeta este `web.config`, que cumple el papel de `frontend/nginx.conf`:

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <system.webServer>
    <rewrite>
      <rules>
        <rule name="API" stopProcessing="true">
          <match url="^api/(.*)" />
          <action type="Rewrite" url="http://localhost:5080/api/{R:1}" />
        </rule>
        <rule name="SPA" stopProcessing="true">
          <match url=".*" />
          <conditions logicalGrouping="MatchAll">
            <add input="{REQUEST_FILENAME}" matchType="IsFile" negate="true" />
            <add input="{REQUEST_FILENAME}" matchType="IsDirectory" negate="true" />
          </conditions>
          <action type="Rewrite" url="/index.html" />
        </rule>
      </rules>
    </rewrite>
    <httpProtocol>
      <customHeaders>
        <remove name="X-Powered-By" />
        <add name="Content-Security-Policy" value="default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob: https://images.unsplash.com; font-src 'self' data:; connect-src 'self'; object-src 'none'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'" />
        <add name="X-Frame-Options" value="DENY" />
        <add name="X-Content-Type-Options" value="nosniff" />
        <add name="Referrer-Policy" value="strict-origin-when-cross-origin" />
        <add name="Permissions-Policy" value="camera=(), microphone=(), geolocation=()" />
        <add name="Strict-Transport-Security" value="max-age=31536000" />
      </customHeaders>
    </httpProtocol>
  </system.webServer>
  <location path="index.html">
    <system.webServer>
      <staticContent>
        <clientCache cacheControlMode="DisableCache" />
      </staticContent>
    </system.webServer>
  </location>
</configuration>
```

La regla `API` reenvía las llamadas a la API interna (requiere ARR con el proxy activo). La regla `SPA` devuelve `index.html` para las rutas de React, como `/empresa/vitrina`. `index.html` va sin caché para que cada versión nueva llegue sin que el usuario limpie el navegador.

## 4. Verificación

1. `https://<dominio>/` muestra la portada y `https://<dominio>/api/health` responde `Healthy`.
2. Abrir directamente `https://<dominio>/login` (comprueba la regla `SPA`).
3. Iniciar sesión con la cuenta OMIL inicial, registrar un vecino de prueba con un comprobante y aprobarlo (comprueba la base y la carpeta de comprobantes).
4. `https://<dominio>/swagger` no debe existir en producción.
5. Revisar las cabeceras con las herramientas del navegador (pestaña *Red*).

Para respaldos, basta un `BACKUP DATABASE` programado de `ProviEmpleaDB` más una copia de la carpeta de comprobantes.

## Entrega a TI para auditoría

La Ficha VcM pide entregar el código fuente para la revisión de seguridad municipal. El repositorio incluye el contrato de la API (`docs/api/openapi.json`), las pruebas (`tests/`, `database/tests/`, `e2e/`) y los diagramas (`docs/diagramas/`). Las decisiones de seguridad del piloto están en `infra/DECISIONES.md`.
