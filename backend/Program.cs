using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProviEmplea.Data;
using ProviEmplea.Models;
using ProviEmplea.Services;

var builder = WebApplication.CreateBuilder(args);

// 1. Configurar CORS para permitir comunicación con el Frontend React (Vite)
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowReactApp",
        policy => policy
            .WithOrigins("http://localhost:5173", "http://localhost:3000") // Puertos comunes de React/Vite
            .AllowAnyMethod()
            .AllowAnyHeader());
});

// 2. Inyección de dependencias del DbContext
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// 3. Servicios de aplicación (capa Services)
builder.Services.AddScoped<IHealthService, HealthService>();
builder.Services.AddScoped<IVecinoService, VecinoService>();
builder.Services.AddScoped<IComunaService, ComunaService>();
builder.Services.AddScoped<IPasswordHasher<Usuario>, PasswordHasher<Usuario>>();
builder.Services.Configure<AlmacenamientoOptions>(builder.Configuration.GetSection(AlmacenamientoOptions.Seccion));
builder.Services.AddSingleton<IAlmacenamientoComprobantes, AlmacenamientoLocalComprobantes>();

// 4. Registrar Controladores y Swagger
builder.Services.AddRouting(options => options.LowercaseUrls = true);
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// 5. Habilitar Middleware en Desarrollo (Swagger)
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "ProviEmplea API v1");
    });
}

// 6. Aplicar Política de CORS
app.UseCors("AllowReactApp");

// app.UseHttpsRedirection(); //comentada porque no se está usando HTTPS en desarrollo
app.UseAuthorization();

app.MapControllers();

app.Run();

// Expone Program al proyecto de pruebas (WebApplicationFactory<Program>).
public partial class Program { }
