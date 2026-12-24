# Instalación en un servidor municipal (Windows Server 2019 e IIS)

> **Probada en IIS 10 Express, no en Windows Server.** La Ficha VcM pide alojar ProviEmplea en la nube privada IFX de la municipalidad, con Windows Server 2019 e IIS. Hasta el 22/12/2026 no se entregó acceso a ese entorno ni a uno de pruebas (QAS). El 23/12/2026 se siguió esta guía en un equipo con Windows 11, con el motor de IIS 10 y los mismos módulos que se instalan en el servidor. La sección [Qué se probó](#qué-se-probó) separa lo comprobado de lo que TI debe validar antes de usarla en producción.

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
- Módulos de IIS [URL Rewrite](https://www.iis.net/downloads/microsoft/url-rewrite) y [Application Request Routing (ARR)](https://www.iis.net/downloads/microsoft/application-request-routing). El proxy de ARR viene apagado; se activa en el paso 3.
- SQL Server 2019 con `sqlcmd`. La base debe quedar en nivel de compatibilidad 150; el código no usa funciones exclusivas de SQL Server 2022.
- Autenticación mixta activada en SQL Server (*Propiedades del servidor → Seguridad*), porque la API entra con usuario y contraseña.
- Un certificado TLS para el dominio público.
- No instalar la característica *Publicación en WebDAV* de IIS: puede bloquear las peticiones `PUT` y `DELETE` de la aplicación.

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
      sqlcmd -S $servidor -E -b -d $base -f 65001 -i $_.FullName
      if ($LASTEXITCODE -ne 0) { throw "Falló $version" }
      sqlcmd -S $servidor -E -b -d $base -Q "INSERT dbo.__SchemaVersions(Version) VALUES (N'$version');"
    }
  }
```

`-f 65001` es obligatorio: los scripts están en UTF-8 y sin esa opción `sqlcmd` guarda mal las tildes (`Ñuñoa` queda como `Ã‘uÃ±oa`) sin mostrar ningún error. Para comprobarlo:

```powershell
sqlcmd -S localhost -E -d ProviEmpleaDB -f 65001 -Q "SELECT COUNT(*) AS Migraciones FROM dbo.__SchemaVersions; SELECT COUNT(*) AS Correctas FROM dbo.Comunas WHERE Nombre = NCHAR(209) + N'u' + NCHAR(241) + N'oa';"
```

Debe responder 27 migraciones y 1 comuna. Con `sqlcmd` 18 o posterior, agregar `-C` a cada llamada si SQL Server usa un certificado autofirmado.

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
  $variables = "[name='ProviEmpleaApi'].environmentVariables"
  # Se quita antes de agregar, para poder repetir el comando con otro valor.
  & $appcmd set config -section:system.applicationHost/applicationPools "/-$variables.[name='$nombre']" /commit:apphost | Out-Null
  & $appcmd set config -section:system.applicationHost/applicationPools "/+$variables.[name='$nombre',value='$valor']" /commit:apphost
}
Set-VariableApi "ASPNETCORE_ENVIRONMENT" "Production"
Set-VariableApi "ConnectionStrings__DefaultConnection" "Server=localhost;Database=ProviEmpleaDB;User Id=proviemplea_api;Password=<clave>;TrustServerCertificate=true;"
Set-VariableApi "Jwt__Key" "<48 bytes aleatorios en base64>"
Set-VariableApi "AllowedHosts" "<dominio público>;localhost"
Set-VariableApi "Cors__AllowedOrigins__0" "https://<dominio público>"
Set-VariableApi "ASPNETCORE_FORWARDEDHEADERS_ENABLED" "true"
```

Con la misma función hay que definir las variables `Privacidad__*` y `Almacenamiento__*` de la tabla. Sin ellas la API no arranca en `Production`.

Los valores no pueden llevar comillas simples ni dobles. Después de cambiar una variable hay que reciclar el grupo de aplicaciones.

| Variable | Para qué |
|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production`: sin Swagger, con HSTS y con todas las validaciones de arranque |
| `ConnectionStrings__DefaultConnection` | Cuenta `proviemplea_api` del paso 1 |
| `Jwt__Key` | Clave para firmar las sesiones; mínimo 32 bytes. Si cambia, se cierran todas las sesiones |
| `AllowedHosts` | El dominio público y `localhost`, separados por punto y coma, sin `*`. `localhost` es necesario porque ARR llama a la API con ese nombre: sin él, todo `/api/` responde 400 |
| `Cors__AllowedOrigins__0` | El origen público con `https://` |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | Detrás del proxy, para que el límite de 10 inicios de sesión por minuto cuente la IP real de cada persona y no la del proxy |
| `Privacidad__EsProvisional`, `Privacidad__Version`, `Privacidad__UrlPolitica`, `Privacidad__TextoConsentimientoDatos`, `Privacidad__TextoConsentimientoInclusion`, `Privacidad__TextoConsentimientoContacto` | Política definitiva (ver bloqueos) |
| `Almacenamiento__Proveedor`, `Almacenamiento__RutaComprobantes` | Carpeta de comprobantes y logos (ver bloqueos). Dar permiso de escritura solo a `IIS AppPool\ProviEmpleaApi`: `icacls <carpeta> /grant "IIS AppPool\ProviEmpleaApi:(OI)(CI)M"` |
| `AdminInicial__Email`, `AdminInicial__Password`, `AdminInicial__Run`, `AdminInicial__NombreCompleto` | Opcional: crea la primera cuenta de la OMIL al iniciar. Quitar las variables después del primer arranque |

Comprobar desde el mismo servidor: `curl.exe http://localhost:5080/api/health` debe responder `Healthy` con `baseDeDatosDisponible: true`. Si la API no arranca, el motivo queda en el Visor de eventos (registro *Aplicación*, orígenes *.NET Runtime* e *IIS AspNetCore Module V2*).

## 3. Interfaz

Compilar con la API en el mismo dominio:

```powershell
cd frontend
npm ci
$env:VITE_API_URL = "/api"; npm run build
New-Item -ItemType Directory -Force C:\inetpub\proviemplea | Out-Null
Copy-Item dist\* C:\inetpub\proviemplea -Recurse -Force
```

Activar el proxy de ARR y quitar las cabeceras que anuncian el software del servidor (vale para todo el IIS):

```powershell
$appcmd = "$env:windir\system32\inetsrv\appcmd.exe"
& $appcmd set config -section:system.webServer/proxy /enabled:true /arrResponseHeader:false /commit:apphost
& $appcmd set config -section:system.webServer/httpProtocol "/-customHeaders.[name='X-Powered-By']" /commit:apphost
```

Si se repite el segundo comando, `appcmd` avisa que no encuentra el elemento: la cabecera ya estaba quitada y se puede seguir.

Crear el sitio `ProviEmplea` apuntando a `C:\inetpub\proviemplea`, con un enlace HTTPS al dominio público y su certificado, y otro HTTP (puerto 80) que solo redirige. Agregar en esa carpeta este `web.config`, que cumple el papel de `frontend/nginx.conf`:

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <system.webServer>
    <rewrite>
      <rules>
        <rule name="HTTPS" stopProcessing="true">
          <match url="(.*)" />
          <conditions>
            <add input="{HTTPS}" pattern="^OFF$" />
          </conditions>
          <action type="Redirect" url="https://{HTTP_HOST}/{R:1}" redirectType="Permanent" />
        </rule>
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
        <add name="Content-Security-Policy" value="default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob: https://images.unsplash.com; font-src 'self' data:; connect-src 'self'; object-src 'none'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'" />
        <add name="X-Frame-Options" value="DENY" />
        <add name="X-Content-Type-Options" value="nosniff" />
        <add name="Referrer-Policy" value="strict-origin-when-cross-origin" />
        <add name="Permissions-Policy" value="camera=(), microphone=(), geolocation=()" />
        <add name="Cross-Origin-Opener-Policy" value="same-origin" />
        <add name="Cross-Origin-Resource-Policy" value="same-origin" />
        <add name="Strict-Transport-Security" value="max-age=31536000" />
      </customHeaders>
    </httpProtocol>
    <security>
      <requestFiltering removeServerHeader="true" />
    </security>
  </system.webServer>
  <location path="index.html">
    <system.webServer>
      <staticContent>
        <clientCache cacheControlMode="DisableCache" />
      </staticContent>
    </system.webServer>
  </location>
  <location path="api">
    <system.webServer>
      <httpProtocol>
        <customHeaders>
          <remove name="X-Content-Type-Options" />
        </customHeaders>
      </httpProtocol>
    </system.webServer>
  </location>
</configuration>
```

La regla `HTTPS` lleva a la dirección segura a quien entra por HTTP. La regla `API` reenvía las llamadas a la API interna (requiere ARR con el proxy activo). La regla `SPA` devuelve `index.html` para las rutas de React, como `/empresa/vitrina`. `index.html` va sin caché para que cada versión nueva llegue sin que el usuario limpie el navegador. El bloque `api` evita que `X-Content-Type-Options` salga dos veces, porque la API ya la envía.

## 4. Verificación

1. `https://<dominio>/` muestra la portada y `https://<dominio>/api/health` responde `Healthy`.
2. Abrir directamente `https://<dominio>/login` (comprueba la regla `SPA`).
3. Iniciar sesión con la cuenta OMIL inicial, registrar un vecino de prueba con un comprobante y aprobarlo (comprueba la base y la carpeta de comprobantes).
4. Desde el servidor, `http://localhost:5080/swagger` debe responder 404. En el dominio público, `/swagger` muestra la propia aplicación por la regla `SPA`.
5. Revisar las cabeceras con las herramientas del navegador (pestaña *Red*).
6. Equivocarse 11 veces seguidas de contraseña debe bloquear el ingreso por un minuto solo para ese equipo. Si bloquea a todos, falta `ASPNETCORE_FORWARDEDHEADERS_ENABLED`.

### Errores frecuentes

| Síntoma | Causa probable |
|---|---|
| Tildes mal escritas en comunas o rubros | Las migraciones se aplicaron sin `-f 65001`. Borrar la base vacía y repetir el paso 1 |
| `/api/` responde 404.4 | El proxy de ARR está apagado |
| `/api/` responde 400 *Bad Request* | Falta `localhost` en `AllowedHosts` |
| La API responde 500.19 (0x8007000d) o 500.21 | Falta el módulo de ASP.NET Core: instalar o reparar el Hosting Bundle |
| El sitio web responde 500.19 (0x8007000d) | Falta URL Rewrite |
| La API responde 500.30 | La API no pudo arrancar: el Visor de eventos indica qué variable falta |

## Respaldos

Basta un `BACKUP DATABASE` programado de `ProviEmpleaDB` más una copia de la carpeta de comprobantes.

## Qué se probó

Prueba del 23/12/2026 en Windows 11, con IIS 10 Express, URL Rewrite, ARR 3, el módulo de ASP.NET Core y .NET 8.0.34, `sqlcmd` 18 para Windows y SQL Server 2019 en un contenedor.

| Parte | Resultado |
|---|---|
| Migraciones con el PowerShell del paso 1 | 27 aplicadas en una base vacía, nivel 150 y tildes correctas, en Windows PowerShell 5.1 y PowerShell 7. Al repetirlo no aplica nada |
| Cuenta `proviemplea_api` | La API funcionó solo con lectura y escritura |
| Comandos `appcmd` de los pasos 2 y 3 | Escriben la configuración correcta en ambas versiones de PowerShell |
| API en modo `Production` | Arranca con una política de prueba y almacenamiento `AzureBlob` sin conexión real. Swagger responde 404 |
| Bloqueos de arranque | Con `AllowedHosts` en `*` o almacenamiento `Local` no arranca (500.30) y el Visor de eventos muestra el motivo |
| Sitio web y proxy | Rutas de React, redirección a HTTPS, cabeceras, errores de la API y límite de ingresos por IP |
| Aplicación completa | Las 110 pruebas E2E pasaron contra el sitio de IIS: 107 en la corrida completa y 3 al repetirlas, dos por el límite de ingresos y por depender de otra prueba, y una tras corregir una cabecera duplicada en esta guía |

La E2E se ejecutó por HTTP y en modo `Development`, porque el almacenamiento local de comprobantes sigue bloqueado en producción.

Falta comprobar en el servidor municipal:

- La instalación de IIS, el Hosting Bundle y los módulos en Windows Server 2019. En la prueba se usaron sus archivos sin instalarlos.
- Que la API reciba las variables desde el grupo de aplicaciones. En la prueba se entregaron directamente al proceso.
- El enlace HTTPS con el certificado real.
- La conexión `-E` con una cuenta de Windows administradora de SQL Server. En la prueba se usó una cuenta SQL.
- Los permisos de `IIS AppPool\ProviEmpleaApi` sobre la carpeta de comprobantes y el arranque en producción con almacenamiento local, cuando se habilite.
- La red, el cortafuegos y los respaldos de la municipalidad.

## Entrega a TI para auditoría

La Ficha VcM pide entregar el código fuente para la revisión de seguridad municipal. El repositorio incluye el contrato de la API (`docs/api/openapi.json`), las pruebas (`tests/`, `database/tests/`, `e2e/`) y los diagramas (`docs/diagramas/`). Las decisiones de seguridad del piloto están en `infra/DECISIONES.md`.
