using System.Reflection;
using System.Text;
using System.Threading.RateLimiting;
using Azure.Identity;
using Azure.Storage.Blobs;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using ProviEmplea.Auth;
using ProviEmplea.Controllers;
using ProviEmplea.Data;
using ProviEmplea.Models;
using ProviEmplea.Services;
using ProviEmplea.Validation;

var builder = WebApplication.CreateBuilder(args);

// En producción solo se atienden los dominios publicados: con "*" la API acepta cualquier
// cabecera Host (enlaces o caché envenenados). Se define con AllowedHosts=<dominio> (PB_20 A5).
if (builder.Environment.IsProduction() && (builder.Configuration["AllowedHosts"] ?? "*").Trim() == "*")
    throw new InvalidOperationException("Defina AllowedHosts con el dominio publicado; \"*\" no se admite en producción.");

// 1. Configurar CORS para el frontend permitido en cada entorno.
var origenesCors = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
if ((builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing")) && origenesCors.Length == 0)
    origenesCors = ["http://localhost:5173", "http://localhost:3000"];

if (origenesCors.Length == 0)
    throw new InvalidOperationException("Defina Cors__AllowedOrigins para habilitar el acceso desde el frontend.");

var origenesNormalizados = origenesCors.Select(origen =>
{
    if (!Uri.TryCreate(origen, UriKind.Absolute, out var uri)
        || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
        || uri.AbsolutePath != "/"
        || !string.IsNullOrEmpty(uri.Query)
        || !string.IsNullOrEmpty(uri.Fragment)
        || !string.IsNullOrEmpty(uri.UserInfo)
        || (!builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing") && uri.Scheme != Uri.UriSchemeHttps))
    {
        throw new InvalidOperationException($"Origen CORS inválido o no seguro: {origen}");
    }

    return uri.GetLeftPart(UriPartial.Authority);
}).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowReactApp",
        policy => policy
            .WithOrigins(origenesNormalizados)
            .AllowAnyMethod()
            .AllowAnyHeader());
});

// 2. Inyección de dependencias del DbContext
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    // Reintenta cortes breves: Azure SQL sin servidor rechaza conexiones mientras se reanuda.
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"),
        sql => sql.EnableRetryOnFailure()));

// 3. Servicios de aplicación (capa Services)
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IHealthService, HealthService>();
builder.Services.AddScoped<IVecinoService, VecinoService>();
builder.Services.AddScoped<IComunaService, ComunaService>();
builder.Services.AddScoped<IPerfilService, PerfilService>();
builder.Services.AddScoped<IAntecedentesService, AntecedentesService>();
builder.Services.AddScoped<IConsentimientoService, ConsentimientoService>();
builder.Services.AddScoped<IAuditoriaDatosService, AuditoriaDatosService>();
builder.Services.AddScoped<IDatosTitularService, DatosTitularService>();
builder.Services.AddScoped<ISolicitudAnonimizacionService, SolicitudAnonimizacionService>();
builder.Services.AddScoped<IEmpresaService, EmpresaService>();
builder.Services.AddScoped<ITalentoService, TalentoService>();
builder.Services.AddScoped<ISolicitudTalentoService, SolicitudTalentoService>();
builder.Services.AddScoped<IEstadisticasService, EstadisticasService>();
builder.Services.AddScoped<IIntermediacionService, IntermediacionService>();
builder.Services.AddScoped<IAdminService, AdminService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddSingleton<ITokenService, TokenService>();
builder.Services.AddScoped<IPasswordHasher<Usuario>, PasswordHasher<Usuario>>();
builder.Services.Configure<AlmacenamientoOptions>(builder.Configuration.GetSection(AlmacenamientoOptions.Seccion));
var proveedorAlmacenamiento = builder.Configuration["Almacenamiento:Proveedor"]
    ?? (builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing") ? "Local" : null);
if (string.Equals(proveedorAlmacenamiento, "Local", StringComparison.OrdinalIgnoreCase))
{
    if (!builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing"))
        throw new InvalidOperationException("El almacenamiento local solo está permitido en Development o Testing.");
    builder.Services.AddSingleton<IAlmacenamientoComprobantes, AlmacenamientoLocalComprobantes>();
}
else if (string.Equals(proveedorAlmacenamiento, "AzureBlob", StringComparison.OrdinalIgnoreCase))
{
    var blobServiceUri = builder.Configuration["Almacenamiento:BlobServiceUri"];
    var blobContenedor = builder.Configuration["Almacenamiento:BlobContenedor"];
    if (!Uri.TryCreate(blobServiceUri, UriKind.Absolute, out var blobUri) || blobUri.Scheme != Uri.UriSchemeHttps)
        throw new InvalidOperationException("Defina Almacenamiento__BlobServiceUri como una URL HTTPS válida.");
    if (string.IsNullOrWhiteSpace(blobContenedor)
        || !System.Text.RegularExpressions.Regex.IsMatch(blobContenedor, "^[a-z0-9][a-z0-9-]{1,61}[a-z0-9]$"))
        throw new InvalidOperationException("Defina Almacenamiento__BlobContenedor con un nombre de contenedor válido.");

    builder.Services.AddSingleton(new BlobServiceClient(blobUri, new DefaultAzureCredential()));
    builder.Services.AddSingleton<IAlmacenamientoComprobantes, AlmacenamientoAzureBlobComprobantes>();
}
else
{
    throw new InvalidOperationException("Defina Almacenamiento__Proveedor como Local (solo Development) o AzureBlob.");
}

builder.Services.AddOptions<PrivacidadOptions>()
    .Bind(builder.Configuration.GetSection(PrivacidadOptions.Seccion))
    .Validate(o => !builder.Environment.IsProduction() || o.TienePoliticaDefinitiva,
        "La politica de privacidad es provisional. Produccion requiere texto, URL y version aprobados por la OMIL y el area juridica.")
    .ValidateOnStart();

// 4. Autenticación JWT. La clave se valida al iniciar: sin Jwt__Key la API no arranca.
builder.Services.AddOptions<JwtOptions>()
    .Bind(builder.Configuration.GetSection(JwtOptions.Seccion))
    .Validate(o => Encoding.UTF8.GetByteCount(o.Key ?? string.Empty) >= JwtOptions.BytesMinimosClave,
        $"Falta la clave JWT o tiene menos de {JwtOptions.BytesMinimosClave} bytes. Defina Jwt__Key (JWT_KEY en .env).")
    .ValidateOnStart();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
    {
        bearer.MapInboundClaims = false; // conservar "sub" y "role" tal como se emiten
        bearer.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Value.Issuer,
            ValidAudience = jwt.Value.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(jwt.Value.ObtenerClaveValidada()),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            NameClaimType = TokenService.ClaimId,
            RoleClaimType = TokenService.ClaimRol,
            ClockSkew = TimeSpan.FromMinutes(1),
        };
        // Una cuenta desactivada (reclutador dado de baja, anonimización solicitada) deja de
        // poder usar su token en el acto, sin esperar los 60 min de vigencia (BL-99, PB_20 A6).
        // ponytail: una consulta por clave primaria en cada petición autenticada; si la carga lo
        // exige, cachear unos segundos (retrasa la baja ese tiempo).
        bearer.Events = new JwtBearerEvents
        {
            OnTokenValidated = async contexto =>
            {
                var db = contexto.HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
                var cuenta = int.TryParse(contexto.Principal?.FindFirst(TokenService.ClaimId)?.Value, out var id)
                    ? await db.Usuarios.Where(u => u.Id == id && u.Activo).Select(u => new { u.DebeCambiarClave })
                        .SingleOrDefaultAsync(contexto.HttpContext.RequestAborted)
                    : null;
                if (cuenta is null) contexto.Fail("La cuenta está desactivada.");
                else if (cuenta.DebeCambiarClave) contexto.HttpContext.Items[nameof(PermiteClaveTemporalAttribute)] = true;
            },
        };
    });
builder.Services.AddAuthorization();

// 5. Límite de intentos de login por IP (frena ataques de fuerza bruta).
// Detrás de un proxy inverso (ingress de Azure, nginx de un solo origen) definir
// ASPNETCORE_FORWARDEDHEADERS_ENABLED=true: sin esa variable todos los clientes comparten la IP
// del proxy y un atacante bloquea el login de todos. Sin proxy no se define, para que nadie
// falsifique X-Forwarded-For (PB_20 A3, ProxyInversoApiTests).
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Con el motivo en `detail`: sin cuerpo, el login mostraba "Correo o contraseña incorrectos".
    options.OnRejected = (contexto, _) => new ValueTask(Results.Problem(
        "Demasiados intentos. Espera un minuto y vuelve a intentarlo.",
        statusCode: StatusCodes.Status429TooManyRequests, title: "Demasiados intentos")
        .ExecuteAsync(contexto.HttpContext));
    options.AddPolicy(AuthController.PoliticaLimiteLogin, context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    // Cambio de contraseña: la cuenta ya está autenticada, así que el límite es por cuenta y no por IP.
    // Frena adivinar la contraseña actual con un token robado sin competir con los logins de otras
    // personas detrás de la misma IP (BL-104).
    options.AddPolicy(DatosTitularController.PoliticaLimiteContrasena, context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.User.FindFirst(TokenService.ClaimId)?.Value ?? "anonimo",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

// 6. Registrar Controladores y Swagger
builder.Services.AddRouting(options => options.LowercaseUrls = true);
builder.Services.AddControllers(MensajesEnEspanol.Configurar)
    .ConfigureApiBehaviorOptions(MensajesEnEspanol.Configurar)
    // Sin el detalle técnico de System.Text.Json en la respuesta (MensajesEnEspanol lo reemplaza).
    .AddJsonOptions(o => o.AllowInputFormatterExceptionMessages = false);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    var xmlPath = Path.Combine(
        AppContext.BaseDirectory,
        $"{Assembly.GetExecutingAssembly().GetName().Name}.xml");
    c.IncludeXmlComments(xmlPath, includeControllerXmlComments: true);

    // Botón "Authorize" en Swagger para probar endpoints protegidos con el token del login.
    var esquema = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Token obtenido en POST /api/auth/login",
        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" },
    };
    c.AddSecurityDefinition("Bearer", esquema);
    c.AddSecurityRequirement(new OpenApiSecurityRequirement { [esquema] = [] });
});

// No anunciar el servidor (Server: Kestrel) y exigir HTTPS al navegador por un año fuera de
// Development. El TLS termina en el ingress de Azure; sin includeSubDomains para no afectar otros
// subdominios municipales (PB_20 A4).
builder.WebHost.ConfigureKestrel(opciones => opciones.AddServerHeader = false);
builder.Services.AddHsts(opciones => opciones.MaxAge = TimeSpan.FromDays(365));

var app = builder.Build();

if (!app.Environment.IsDevelopment())
    app.UseHsts();

// El navegador no debe adivinar el tipo de contenido (p. ej. un comprobante servido como PDF).
// Hallazgo del escaneo ZAP de PB_19 (alerta 10021).
app.Use((contexto, siguiente) =>
{
    contexto.Response.Headers.XContentTypeOptions = "nosniff";
    return siguiente();
});

// 7. Habilitar Middleware en Desarrollo (Swagger)
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "ProviEmplea API v1");
    });
}

// 8. Aplicar Política de CORS
app.UseCors("AllowReactApp");

// app.UseHttpsRedirection(); //comentada porque no se está usando HTTPS en desarrollo
app.UseAuthentication();
app.UseAuthorization();

// Con clave temporal (T-07) solo se puede ver la sesión y cambiar la clave: la regla vale en la API,
// no solo en la pantalla que la pide.
app.Use((contexto, siguiente) =>
{
    var endpoint = contexto.GetEndpoint();
    return contexto.Items.ContainsKey(nameof(PermiteClaveTemporalAttribute))
        && endpoint?.Metadata.GetMetadata<IAuthorizeData>() is not null
        && endpoint.Metadata.GetMetadata<PermiteClaveTemporalAttribute>() is null
        ? Results.Problem("Cambia tu contraseña temporal para usar la plataforma.",
            statusCode: StatusCodes.Status403Forbidden, title: "Cambio de contraseña obligatorio").ExecuteAsync(contexto)
        : siguiente();
});

app.UseRateLimiter(); // después de autenticar: el límite del cambio de contraseña usa la cuenta del token

app.MapControllers();

await app.InicializarAdminAsync();

app.Run();

// Expone Program al proyecto de pruebas (WebApplicationFactory<Program>).
public partial class Program { }
