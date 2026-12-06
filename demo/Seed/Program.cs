using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using ProviEmplea.Auth;
using ProviEmplea.Data;
using ProviEmplea.Models;
using ProviEmplea.Validation;

internal static class Program
{
    // DEMO_SEED_TALENTOS permite un volumen mayor para la prueba de carga de PB_19 (tests/carga/).
    private static readonly int CantidadTalentos =
        int.TryParse(Environment.GetEnvironmentVariable("DEMO_SEED_TALENTOS"), out var cantidad) && cantidad > 0 ? cantidad : 30;
    private const int CantidadEmpresas = 5;
    // Uno de cada cinco perfiles (EsDiscapacidadConConsentimiento): 6 con los 30 de la demo.
    private static readonly int CantidadDiscapacidadConsentida = (CantidadTalentos + 4) / 5;
    private const string DominioDemo = "demo.invalid";
    private const string EmailOmil01 = "omil01@demo.invalid";
    private const string EmailOmil02 = "omil02@demo.invalid";
    private const string EstadoAprobado = EstadosValidacion.Aprobada;

    private static readonly string[] Nombres =
    [
        "Valeria Soto", "Joaquín Rivas", "Daniela Muñoz", "Tomás Fuentes", "Camila Reyes",
        "Matías Herrera", "Fernanda Vega", "Benjamín Castro", "Isidora Silva", "Nicolás Paredes",
        "Antonia Lagos", "Vicente Morales", "Catalina Rojas", "Sebastián Vidal", "Josefa Araya",
        "Gabriel Contreras", "Florencia Peña", "Ignacio Salas", "Martina Bravo", "Agustín Leiva",
        "Emilia Torres", "Cristóbal Navarro", "Trinidad Campos", "Maximiliano Vera", "Amanda Figueroa",
        "Renato Espinoza", "Constanza Miranda", "Felipe Cárdenas", "Javiera Molina", "Diego Sepúlveda"
    ];

    private static readonly RolSeed[] PerfilesTipo =
    [
        new("Analista de datos", "Universitaria", ["SQL", "Power BI", "Excel avanzado", "Python"]),
        new("Técnico en electricidad", "Técnica", ["Instalaciones eléctricas", "Mantención", "Lectura de planos"]),
        new("Diseñador gráfico", "Universitaria", ["Illustrator", "Figma", "Diseño editorial"]),
        new("Asistente administrativo", "Media", ["Excel", "Gestión documental", "Atención de público"]),
        new("Desarrollador web", "Técnica", ["JavaScript", "React", "C#"]),
        new("Técnico en logística", "Técnica", ["Control de inventario", "WMS", "Despacho"]),
        new("Ejecutivo comercial", "Media", ["Ventas", "CRM", "Negociación"]),
        new("Analista de recursos humanos", "Universitaria", ["Selección", "Remuneraciones", "Excel"]),
        new("Técnico en enfermería", "Técnica", ["Atención clínica", "Primeros auxilios", "Registro clínico"]),
        new("Maestro de cocina", "Media", ["Manipulación de alimentos", "Producción", "Trabajo en equipo"]),
        new("Técnico en mantenimiento", "Técnica", ["Mantenimiento preventivo", "Mecánica", "Seguridad"]),
        new("Educador diferencial", "Universitaria", ["Planificación educativa", "Inclusión", "Trabajo colaborativo"]),
        new("Contador auditor", "Universitaria", ["Contabilidad", "Análisis financiero", "Tributación"]),
        new("Operador de bodega", "Básica", ["Picking", "Orden de bodega", "Grúa horquilla"]),
        new("Diseñador UX", "Técnica", ["Prototipado", "Figma", "Investigación de usuarios"])
    ];

    private static readonly string[] EmpresasAnteriores =
    [
        "Servicios del Valle Demo", "Comercial Horizonte Ficticia", "Soluciones Cordillera Demo",
        "Cooperativa Nuevo Rumbo", "Logística Buen Camino"
    ];

    private static readonly string[] Cursos =
    [
        "Herramientas digitales para el trabajo", "Comunicación efectiva", "Prevención de riesgos laborales",
        "Atención inclusiva", "Excel aplicado a la gestión", "Seguridad y salud ocupacional"
    ];

    private static readonly string[] RazonesSociales =
    [
        "Comercial Horizonte Demo SpA", "Servicios Cordillera Ficticia Ltda.",
        "Tecnología Nuevo Rumbo SpA", "Logística Buen Camino Demo Ltda.",
        "Consultora Puentes de Prueba SpA"
    ];

    public static async Task Main()
    {
        if (Environment.GetEnvironmentVariable("DEMO_SEED_RESET") != "SI")
            throw new InvalidOperationException("Este seed reemplaza los datos operativos; confirme con DEMO_SEED_RESET=SI.");

        var password = Environment.GetEnvironmentVariable("DEMO_SEED_PASSWORD");
        if (string.IsNullOrWhiteSpace(password) || password.Length < InicializadorAdmin.LargoMinimoPassword)
            throw new InvalidOperationException(
                $"Defina DEMO_SEED_PASSWORD con al menos {InicializadorAdmin.LargoMinimoPassword} caracteres.");

        var saPassword = Environment.GetEnvironmentVariable("MSSQL_SA_PASSWORD");
        if (string.IsNullOrWhiteSpace(saPassword))
            throw new InvalidOperationException("No se encontró MSSQL_SA_PASSWORD en el entorno.");

        var connectionString = CrearConnectionStringLocal(saPassword);
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        await using var db = new ApplicationDbContext(options);
        if (!await db.Database.CanConnectAsync())
            throw new InvalidOperationException("No se pudo conectar a ProviEmpleaDB. Inicie el stack antes del seed.");

        var raiz = BuscarRaizRepositorio();
        var privacidad = LeerPrivacidad(Path.Combine(raiz, "backend", "appsettings.json"));
        var ahora = DateTime.UtcNow;
        var hasher = new PasswordHasher<Usuario>();

        await using var transaccion = await db.Database.BeginTransactionAsync();
        var providencia = await db.Comunas
            .Where(c => c.EsProvidencia)
            .OrderBy(c => c.Id)
            .FirstOrDefaultAsync()
            ?? throw new InvalidOperationException("No se encontró la comuna de Providencia.");
        var adminPrincipal = await ObtenerAdminPrincipalAsync(db, hasher, providencia.Id, password);
        if (adminPrincipal.Email == EmailOmil02)
            throw new InvalidOperationException("ADMIN_EMAIL no puede ser el correo reservado para el segundo usuario OMIL demo.");

        await ReemplazarDatosOperativosAsync(db, adminPrincipal.Id);

        var rubros = await db.CategoriasEmpleo.OrderBy(c => c.Id).ToListAsync();
        if (rubros.Count == 0)
            throw new InvalidOperationException("No hay rubros cargados; aplique las migraciones y semillas de la base.");

        var admin02 = await UpsertUsuarioAsync(
            db, hasher, EmailOmil02, RunDesdeBase(97_000_002), "Coordinación OMIL Demo 02",
            Roles.AdminOmil, providencia.Id, password);

        var talentos = new List<(Usuario Usuario, RolSeed Rol, int Indice)>();
        for (var i = 0; i < CantidadTalentos; i++)
        {
            var email = $"talento{i + 1:00}@{DominioDemo}";
            var usuario = await UpsertUsuarioAsync(
                db, hasher, email, RunDesdeBase(99_000_001 + i), Nombres[i % Nombres.Length],
                Roles.Vecino, providencia.Id, password);
            talentos.Add((usuario, PerfilesTipo[i % PerfilesTipo.Length], i));
        }

        var empresas = new List<(Usuario Usuario, int Indice)>();
        for (var i = 0; i < CantidadEmpresas; i++)
        {
            var email = $"rrhh{i + 1:00}@empresa{i + 1:00}.{DominioDemo}";
            var usuario = await UpsertUsuarioAsync(
                db, hasher, email, RunDesdeBase(98_000_001 + i),
                $"Representante Empresa Demo {i + 1:00}", Roles.Empresa,
                providencia.Id, password);
            empresas.Add((usuario, i));
        }

        await db.SaveChangesAsync();

        var perfiles = new List<(PerfilLaboral Perfil, RolSeed Rol, int Indice)>();
        foreach (var (usuario, rol, indice) in talentos)
        {
            var perfil = await db.PerfilesLaborales.SingleOrDefaultAsync(p => p.UsuarioId == usuario.Id);
            if (perfil is null)
            {
                perfil = new PerfilLaboral { UsuarioId = usuario.Id };
                db.PerfilesLaborales.Add(perfil);
            }

            var competencias = rol.Competencias;
            var idiomas = IdiomasPara(indice);
            var marcaDiscapacidad = EsDiscapacidadConConsentimiento(indice);
            perfil.CarreraOcupacion = rol.Ocupacion;
            perfil.NivelEducacional = rol.NivelEducacional;
            perfil.ResumenLaboral =
                $"Experiencia en {rol.Ocupacion.ToLowerInvariant()}, con énfasis en {competencias[0]} y {competencias[1]}. " +
                "Orientación a resultados, colaboración y mejora continua.";
            perfil.AnosExperiencia = indice % 16 + 1;
            perfil.PretensionRenta = 650_000m + indice * 35_000m;
            perfil.CompetenciasTecnicas = string.Join(", ", competencias);
            perfil.Idiomas = string.Join(", ", idiomas.Select(x => $"{x.Nombre} {x.Nivel}"));
            perfil.DiscapacidadLey21015 = marcaDiscapacidad ? true : null;
            perfil.FechaActualizacion = ahora;
            perfiles.Add((perfil, rol, indice));

            await AsegurarConsentimientoAsync(
                db, usuario.Id, TiposConsentimiento.DatosPersonales, true, privacidad, ahora);
            await AsegurarConsentimientoAsync(
                db, usuario.Id, TiposConsentimiento.InclusionLaboral, marcaDiscapacidad, privacidad, ahora);
        }

        var empresasCreadas = new List<Empresa>();
        for (var i = 0; i < empresas.Count; i++)
        {
            var (usuario, indice) = empresas[i];
            var rutEmpresa = RutEmpresaDesdeBase(99_700_001 + indice);
            if (await db.Empresas.AnyAsync(e => e.RutEmpresa == rutEmpresa && e.UsuarioId != usuario.Id))
                throw new InvalidOperationException($"El RUT reservado para la empresa demo {indice + 1:00} ya está ocupado.");

            var empresa = await db.Empresas.SingleOrDefaultAsync(e => e.UsuarioId == usuario.Id);
            if (empresa is null)
            {
                empresa = new Empresa { UsuarioId = usuario.Id };
                db.Empresas.Add(empresa);
            }

            var dominio = $"empresa{indice + 1:00}.{DominioDemo}";
            empresa.RutEmpresa = rutEmpresa;
            empresa.RazonSocial = RazonesSociales[indice];
            empresa.SectorIndustrialId = rubros[indice % rubros.Count].Id;
            empresa.TipoEmpresa = TiposEmpresa.Todos[indice % TiposEmpresa.Todos.Length];
            empresa.Beneficios = "Capacitación y acompañamiento de equipo (dato de prueba).";
            empresa.DominioCorreo = dominio;
            empresa.EstadoValidacion = EstadoAprobado;

            var membresia = await db.UsuariosEmpresa.SingleOrDefaultAsync(m => m.UsuarioId == usuario.Id);
            if (membresia is null)
                db.UsuariosEmpresa.Add(new UsuarioEmpresa
                {
                    UsuarioId = usuario.Id,
                    Empresa = empresa,
                    Rol = RolesEmpresa.Administrador,
                    FechaAlta = ahora
                });
            else
            {
                membresia.Empresa = empresa;
                membresia.Rol = RolesEmpresa.Administrador;
            }

            await AsegurarConsentimientoAsync(
                db, usuario.Id, TiposConsentimiento.DatosPersonales, true, privacidad, ahora);
            empresasCreadas.Add(empresa);
        }

        await db.SaveChangesAsync();

        var perfilIds = perfiles.Select(x => x.Perfil.Id).ToArray();
        await db.AntecedentesEducacionales.Where(x => perfilIds.Contains(x.PerfilLaboralId)).ExecuteDeleteAsync();
        await db.ExperienciasLaborales.Where(x => perfilIds.Contains(x.PerfilLaboralId)).ExecuteDeleteAsync();
        await db.IdiomasPerfil.Where(x => perfilIds.Contains(x.PerfilLaboralId)).ExecuteDeleteAsync();
        await db.CursosComplementarios.Where(x => perfilIds.Contains(x.PerfilLaboralId)).ExecuteDeleteAsync();

        var estudios = new List<AntecedenteEducacional>();
        var experiencias = new List<ExperienciaLaboral>();
        var idiomasPerfil = new List<IdiomaPerfil>();
        var cursos = new List<CursoComplementario>();
        foreach (var (perfil, rol, indice) in perfiles)
        {
            estudios.Add(CrearEstudio(perfil.Id, rol, indice));
            experiencias.AddRange(CrearExperiencias(perfil.Id, rol, indice));
            idiomasPerfil.AddRange(IdiomasPara(indice).Select(x => new IdiomaPerfil
            {
                PerfilLaboralId = perfil.Id,
                Nombre = x.Nombre,
                Nivel = x.Nivel
            }));
            cursos.AddRange(CursosPara(indice).Select(x => new CursoComplementario
            {
                PerfilLaboralId = perfil.Id,
                Nombre = x.Nombre,
                AnioObtencion = x.Anio
            }));
        }

        db.AntecedentesEducacionales.AddRange(estudios);
        db.ExperienciasLaborales.AddRange(experiencias);
        db.IdiomasPerfil.AddRange(idiomasPerfil);
        db.CursosComplementarios.AddRange(cursos);

        adminPrincipal.EstadoValidacion = EstadoAprobado;
        adminPrincipal.Activo = true;
        admin02.EstadoValidacion = EstadoAprobado;

        await db.SaveChangesAsync();

        foreach (var usuario in talentos.Select(x => x.Usuario))
            await AsegurarAuditoriaAprobacionAsync(db, TiposCuenta.Vecino, usuario.Id, adminPrincipal.Id, ahora);
        foreach (var empresa in empresasCreadas)
            await AsegurarAuditoriaAprobacionAsync(db, TiposCuenta.Empresa, empresa.Id, adminPrincipal.Id, ahora);
        await db.SaveChangesAsync();

        await VerificarSeedAsync(db, adminPrincipal.Id, talentos, empresas, perfiles);
        await transaccion.CommitAsync();

        Console.WriteLine($"Talentos aprobados y visibles: {CantidadTalentos} (2 experiencias, 1 formación, 2 cursos y 2 idiomas cada uno).");
        Console.WriteLine($"Marca Ley 21.015 con consentimiento explícito: {CantidadDiscapacidadConsentida} perfiles.");
        Console.WriteLine($"Empresas aprobadas: {CantidadEmpresas}. Cuentas OMIL disponibles: 2; cuenta secundaria: {EmailOmil02}.");
        Console.WriteLine("Datos operativos reemplazados; se conservó el administrador principal, los catálogos y las migraciones.");
    }

    private static async Task<Usuario> ObtenerAdminPrincipalAsync(
        ApplicationDbContext db, IPasswordHasher<Usuario> hasher, int comunaId, string passwordDemo)
    {
        var emailConfigurado = Environment.GetEnvironmentVariable("ADMIN_EMAIL")?.Trim().ToLowerInvariant();
        Usuario? admin = null;
        if (!string.IsNullOrWhiteSpace(emailConfigurado))
            admin = await db.Usuarios.SingleOrDefaultAsync(u => u.Email == emailConfigurado);
        if (admin is not null && admin.TipoUsuario != Roles.AdminOmil)
            throw new InvalidOperationException("ADMIN_EMAIL ya existe con un rol distinto de AdminOMIL.");

        if (admin is null && string.IsNullOrWhiteSpace(emailConfigurado))
            admin = await db.Usuarios
                .Where(u => u.TipoUsuario == Roles.AdminOmil)
                .OrderBy(u => u.Id)
                .FirstOrDefaultAsync();

        if (admin is not null)
            return admin;

        var email = emailConfigurado ?? EmailOmil01;
        var password = emailConfigurado is null ? passwordDemo : Environment.GetEnvironmentVariable("ADMIN_PASSWORD");
        var run = emailConfigurado is null
            ? RunDesdeBase(97_000_001)
            : RunChileno.Normalizar(Environment.GetEnvironmentVariable("ADMIN_RUN"));
        if (string.IsNullOrWhiteSpace(password) || password.Length < InicializadorAdmin.LargoMinimoPassword || run is null)
            throw new InvalidOperationException("Para crear el administrador OMIL inicial, configure ADMIN_EMAIL, ADMIN_PASSWORD y ADMIN_RUN.");
        if (await db.Usuarios.AnyAsync(u => u.Run == run))
            throw new InvalidOperationException("El RUN configurado para ADMIN_EMAIL ya está ocupado.");

        admin = new Usuario
        {
            Run = run,
            NombreCompleto = Environment.GetEnvironmentVariable("ADMIN_NOMBRE") ?? "Administrador OMIL",
            Email = email,
            ComunaId = comunaId,
            TipoUsuario = Roles.AdminOmil,
            EstadoValidacion = EstadoAprobado,
            Activo = true
        };
        admin.PasswordHash = hasher.HashPassword(admin, password);
        db.Usuarios.Add(admin);
        await db.SaveChangesAsync();
        return admin;
    }

    private static async Task ReemplazarDatosOperativosAsync(ApplicationDbContext db, int adminPrincipalId)
    {
        await db.ValidacionesCuenta.ExecuteDeleteAsync();
        await db.AuditoriaAccesoDatos.ExecuteDeleteAsync();
        await db.SolicitudesAnonimizacion.ExecuteDeleteAsync();
        await db.Consentimientos.ExecuteDeleteAsync();
        await db.ComprobantesResidencia.ExecuteDeleteAsync();
        await db.SolicitudesTalento.ExecuteDeleteAsync();
        await db.Postulaciones.ExecuteDeleteAsync();
        await db.OfertasLaborales.ExecuteDeleteAsync();
        await db.UsuariosEmpresa.ExecuteDeleteAsync();
        await db.Empresas.ExecuteDeleteAsync();
        await db.AntecedentesEducacionales.ExecuteDeleteAsync();
        await db.ExperienciasLaborales.ExecuteDeleteAsync();
        await db.IdiomasPerfil.ExecuteDeleteAsync();
        await db.CursosComplementarios.ExecuteDeleteAsync();
        await db.PerfilesLaborales.ExecuteDeleteAsync();
        await db.Usuarios.Where(u => u.Id != adminPrincipalId).ExecuteDeleteAsync();
    }

    private static async Task<Usuario> UpsertUsuarioAsync(
        ApplicationDbContext db,
        IPasswordHasher<Usuario> hasher,
        string email,
        string run,
        string nombre,
        string tipo,
        int comunaId,
        string password)
    {
        var usuario = await db.Usuarios.SingleOrDefaultAsync(u => u.Email == email);
        if (usuario is not null && usuario.TipoUsuario != tipo)
            throw new InvalidOperationException($"La cuenta demo {email} ya existe con otro rol.");

        if (await db.Usuarios.AnyAsync(u => u.Run == run && u.Email != email))
            throw new InvalidOperationException($"El RUN reservado para la cuenta demo {email} ya está ocupado.");

        if (usuario is null)
        {
            usuario = new Usuario { Email = email, TipoUsuario = tipo };
            db.Usuarios.Add(usuario);
        }

        usuario.Run = run;
        usuario.NombreCompleto = nombre;
        usuario.Telefono = null;
        usuario.Direccion = null;
        usuario.ComunaId = comunaId;
        usuario.Activo = true;
        usuario.EstadoValidacion = EstadoAprobado;
        usuario.PasswordHash = hasher.HashPassword(usuario, password);
        return usuario;
    }

    private static AntecedenteEducacional CrearEstudio(int perfilId, RolSeed rol, int indice)
    {
        var egreso = 2018 + indice % 8;
        var titulo = rol.NivelEducacional is "Técnica" or "Universitaria"
            ? rol.Ocupacion
            : rol.NivelEducacional == "Básica" ? "Enseñanza básica completa" : "Enseñanza media completa";
        return new AntecedenteEducacional
        {
            PerfilLaboralId = perfilId,
            Titulo = titulo,
            NivelEducacional = rol.NivelEducacional,
            Institucion = $"Instituto de Formación Demo {(indice % 4) + 1}",
            FechaInicio = new DateOnly(egreso - 3, 3, 1),
            FechaTermino = new DateOnly(egreso, 12, 1),
            EnCurso = false
        };
    }

    private static IEnumerable<ExperienciaLaboral> CrearExperiencias(int perfilId, RolSeed rol, int indice)
    {
        var inicioAnterior = 2014 + indice % 6;
        var inicioReciente = 2020 + indice % 4;
        var actual = indice % 3 == 0;
        yield return new ExperienciaLaboral
        {
            PerfilLaboralId = perfilId,
            Empresa = EmpresasAnteriores[indice % EmpresasAnteriores.Length],
            Cargo = rol.Ocupacion,
            Descripcion = $"Ejecución de tareas de {rol.Competencias[0]} y coordinación de actividades del área.",
            FechaInicio = new DateOnly(inicioAnterior, 1, 1),
            FechaTermino = new DateOnly(inicioAnterior + 2, 12, 1),
            ActualmenteTrabajando = false
        };
        yield return new ExperienciaLaboral
        {
            PerfilLaboralId = perfilId,
            Empresa = EmpresasAnteriores[(indice + 2) % EmpresasAnteriores.Length],
            Cargo = rol.Ocupacion,
            Descripcion = $"Desarrollo de funciones de {rol.Competencias[1]} y mejora de procesos de trabajo.",
            FechaInicio = new DateOnly(inicioReciente, 2, 1),
            FechaTermino = actual ? null : new DateOnly(inicioReciente + 1, 11, 1),
            ActualmenteTrabajando = actual
        };
    }

    private static IReadOnlyList<(string Nombre, string Nivel)> IdiomasPara(int indice)
    {
        var niveles = new[] { "Básico", "Intermedio", "Avanzado" };
        return
        [
            ("Español", "Nativo"),
            ("Inglés", niveles[indice % niveles.Length])
        ];
    }

    private static IReadOnlyList<(string Nombre, int Anio)> CursosPara(int indice) =>
    [
        (Cursos[indice % Cursos.Length], 2022 + indice % 5),
        (Cursos[(indice + 3) % Cursos.Length], 2021 + indice % 6)
    ];

    private static bool EsDiscapacidadConConsentimiento(int indice) => indice % 5 == 0;

    private static async Task AsegurarConsentimientoAsync(
        ApplicationDbContext db,
        int usuarioId,
        string tipo,
        bool aceptado,
        PrivacidadSeed privacidad,
        DateTime fechaUtc)
    {
        var ultimo = await db.Consentimientos
            .Where(c => c.UsuarioId == usuarioId && c.Tipo == tipo)
            .OrderByDescending(c => c.FechaUtc)
            .ThenByDescending(c => c.Id)
            .FirstOrDefaultAsync();
        if (ultimo is not null && ultimo.Aceptado == aceptado && ultimo.VersionDocumento == privacidad.Version)
            return;

        db.Consentimientos.Add(new Consentimiento
        {
            UsuarioId = usuarioId,
            Tipo = tipo,
            Aceptado = aceptado,
            VersionDocumento = privacidad.Version,
            UrlDocumento = privacidad.Url,
            TextoConsentimiento = tipo == TiposConsentimiento.InclusionLaboral
                ? privacidad.TextoInclusion
                : privacidad.TextoDatos,
            FechaUtc = fechaUtc,
            Origen = "SeedDemoCV"
        });
    }

    private static async Task AsegurarAuditoriaAprobacionAsync(
        ApplicationDbContext db, string tipo, int cuentaId, int adminId, DateTime fechaUtc)
    {
        var existe = await db.ValidacionesCuenta.AnyAsync(v =>
            v.TipoCuenta == tipo && v.CuentaId == cuentaId && v.EstadoNuevo == EstadoAprobado);
        if (existe) return;

        db.ValidacionesCuenta.Add(new ValidacionCuenta
        {
            TipoCuenta = tipo,
            CuentaId = cuentaId,
            EstadoNuevo = EstadoAprobado,
            Motivo = "Aprobación de cuenta ficticia para pruebas de la plataforma.",
            AdminId = adminId,
            Fecha = fechaUtc
        });
    }

    private static async Task VerificarSeedAsync(
        ApplicationDbContext db,
        int adminPrincipalId,
        IReadOnlyCollection<(Usuario Usuario, RolSeed Rol, int Indice)> talentos,
        IReadOnlyCollection<(Usuario Usuario, int Indice)> empresas,
        IReadOnlyCollection<(PerfilLaboral Perfil, RolSeed Rol, int Indice)> perfiles)
    {
        var codigos = perfiles.Select(x => CodigoTalento.Formatear(x.Perfil.Id)).ToArray();
        var filas = await db.Vitrina.AsNoTracking()
            .Where(v => codigos.Contains(v.CodigoTalento))
            .ToListAsync();
        if (filas.Count != CantidadTalentos)
            throw new InvalidOperationException($"La vista ciega expuso {filas.Count} de {CantidadTalentos} perfiles de prueba.");

        foreach (var fila in filas)
        {
            if (LongitudArreglo(fila.ExperienciasLaboralesJson) != 2
                || LongitudArreglo(fila.AntecedentesEducacionalesJson) != 1
                || LongitudArreglo(fila.CursosComplementariosJson) != 2
                || LongitudArreglo(fila.IdiomasJson) != 2)
                throw new InvalidOperationException($"El perfil {fila.CodigoTalento} no contiene todos los antecedentes esperados.");
        }

        if (filas.Count(v => v.DiscapacidadLey21015 == true) != CantidadDiscapacidadConsentida)
            throw new InvalidOperationException($"La vista no refleja las {CantidadDiscapacidadConsentida} marcas con consentimiento explícito.");

        var empresaUsuarioIds = empresas.Select(x => x.Usuario.Id).ToArray();
        var cantidadEmpresas = await db.Empresas.CountAsync(e =>
            empresaUsuarioIds.Contains(e.UsuarioId) && e.EstadoValidacion == EstadoAprobado);
        if (cantidadEmpresas != CantidadEmpresas)
            throw new InvalidOperationException($"Se verificaron {cantidadEmpresas} de {CantidadEmpresas} empresas aprobadas.");

        var cantidadOmil = await db.Usuarios.CountAsync(u =>
            (u.Id == adminPrincipalId || u.Email == EmailOmil02)
            && u.TipoUsuario == Roles.AdminOmil
            && u.EstadoValidacion == EstadoAprobado);
        if (cantidadOmil != 2 || talentos.Count != CantidadTalentos)
            throw new InvalidOperationException("No se verificó la cantidad solicitada de cuentas demo.");
    }

    private static int LongitudArreglo(string? json)
    {
        using var documento = JsonDocument.Parse(json ?? "[]");
        return documento.RootElement.GetArrayLength();
    }

    private static string CrearConnectionStringLocal(string password)
    {
        var connection = new SqlConnectionStringBuilder
        {
            DataSource = $"{Environment.GetEnvironmentVariable("DEMO_SEED_DB_HOST") ?? "proviemplea-db"},1433",
            InitialCatalog = "ProviEmpleaDB",
            UserID = "sa",
            Password = password,
            TrustServerCertificate = true,
            Encrypt = false,
            ConnectTimeout = 10
        };
        return connection.ConnectionString;
    }

    private static string BuscarRaizRepositorio()
    {
        for (var actual = new DirectoryInfo(Environment.CurrentDirectory); actual is not null; actual = actual.Parent)
            if (File.Exists(Path.Combine(actual.FullName, "backend", "ProviEmplea.Api.csproj")))
                return actual.FullName;

        throw new DirectoryNotFoundException("Ejecute el seed desde la raíz del repositorio.");
    }

    private static PrivacidadSeed LeerPrivacidad(string ruta)
    {
        using var documento = JsonDocument.Parse(File.ReadAllText(ruta));
        var privacidad = documento.RootElement.GetProperty("Privacidad");
        return new PrivacidadSeed(
            privacidad.GetProperty("Version").GetString()!,
            privacidad.GetProperty("UrlPolitica").GetString()!,
            privacidad.GetProperty("TextoConsentimientoDatos").GetString()!,
            privacidad.GetProperty("TextoConsentimientoInclusion").GetString()!);
    }

    private static string RunDesdeBase(int cuerpo)
    {
        var digitos = cuerpo.ToString(CultureInfo.InvariantCulture);
        var suma = 0;
        var factor = 2;
        for (var i = digitos.Length - 1; i >= 0; i--)
        {
            suma += (digitos[i] - '0') * factor;
            factor = factor == 7 ? 2 : factor + 1;
        }

        var verificador = (11 - suma % 11) switch
        {
            11 => '0',
            10 => 'K',
            var valor => (char)('0' + valor)
        };
        var run = $"{digitos}-{verificador}";
        return RunChileno.Normalizar(run)
            ?? throw new InvalidOperationException("No se pudo generar un RUN de prueba válido.");
    }

    private static string RutEmpresaDesdeBase(int cuerpo) => RunDesdeBase(cuerpo);

    private sealed record RolSeed(string Ocupacion, string NivelEducacional, string[] Competencias);
    private sealed record PrivacidadSeed(string Version, string Url, string TextoDatos, string TextoInclusion);
}
