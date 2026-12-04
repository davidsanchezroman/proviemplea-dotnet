using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using ProviEmplea.Data;
using ProviEmplea.DTOs;
using ProviEmplea.Models;

namespace ProviEmplea.Api.Tests.Soporte;

/// <summary>
/// Contexto para pruebas con EF InMemory. La BD en memoria no ejecuta vistas SQL, así que
/// vw_cv_ciego se reproduce aquí con las mismas reglas (solo vecinos activos y aprobados, renta por rango).
/// Lo que depende de SQL Server (búsqueda sin tildes, CI_AI) lo cubre database/tests/06_vitrina.sql.
/// Si cambia la vista, actualizar también esta consulta.
/// </summary>
public class ContextoPruebas : ApplicationDbContext
{
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web);

    public ContextoPruebas(DbContextOptions<ContextoPruebas> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<TalentoVitrina>().ToInMemoryQuery(() =>
            from p in Set<PerfilLaboral>()
            join u in Set<Usuario>() on p.UsuarioId equals u.Id
            where u.TipoUsuario == "Vecino" && u.Activo && u.EstadoValidacion == "Aprobada"
                && p.FechaContratacionUtc == null
                && Set<Consentimiento>().Where(c => c.UsuarioId == u.Id && c.Tipo == TiposConsentimiento.DatosPersonales)
                    .OrderByDescending(c => c.FechaUtc).ThenByDescending(c => c.Id)
                    .Select(c => c.Aceptado).FirstOrDefault()
            select new TalentoVitrina
            {
                CodigoTalento = CodigoTalento.Formatear(p.Id),
                CarreraOcupacion = p.CarreraOcupacion,
                ResumenLaboral = p.ResumenLaboral,
                NivelEducacional = p.NivelEducacional,
                AnosExperiencia = p.AnosExperiencia,
                CompetenciasTecnicas = p.CompetenciasTecnicas,
                // ponytail: V17 arma Idiomas con STRING_AGG desde IdiomasPerfil; PerfilService guarda la columna
                // legada con el mismo formato ("Nombre Nivel", ", "). InMemory no filtra sobre un agregado.
                Idiomas = p.Idiomas,
                IdiomasJson = JsonSerializer.Serialize(
                    Set<IdiomaPerfil>().Where(i => i.PerfilLaboralId == p.Id)
                        .OrderBy(i => i.Id)
                        .Select(i => new IdiomaPerfilDto { Nombre = i.Nombre, Nivel = i.Nivel })
                        .ToList(), OpcionesJson),
                AntecedentesEducacionalesJson = JsonSerializer.Serialize(
                    Set<AntecedenteEducacional>().Where(a => a.PerfilLaboralId == p.Id)
                        .OrderByDescending(a => a.FechaInicio).ThenByDescending(a => a.Id)
                        .Select(a => new AntecedenteEducacionalAnonimoDto(
                            a.NivelEducacional,
                            a.EnCurso ? null : a.FechaTermino.HasValue ? a.FechaTermino.Value.Year : null,
                            a.NivelEducacional == "Técnica" || a.NivelEducacional == "Universitaria" ? a.Titulo : null,
                            a.EnCurso))
                        .ToList(), OpcionesJson),
                ExperienciasLaboralesJson = JsonSerializer.Serialize(
                    Set<ExperienciaLaboral>().Where(a => a.PerfilLaboralId == p.Id)
                        .OrderByDescending(a => a.FechaInicio).ThenByDescending(a => a.Id)
                        .Select(a => new ExperienciaLaboralAnonimaDto(
                            a.Empresa, a.Cargo, a.FechaInicio.Year,
                            a.FechaTermino.HasValue ? a.FechaTermino.Value.Year : null,
                            a.Descripcion, a.ActualmenteTrabajando))
                        .ToList(), OpcionesJson),
                CursosComplementariosJson = JsonSerializer.Serialize(
                    Set<CursoComplementario>().Where(c => c.PerfilLaboralId == p.Id)
                        .OrderByDescending(c => c.AnioObtencion).ThenBy(c => c.Id)
                        .Select(c => new CursoComplementarioAnonimoDto(c.Nombre, c.AnioObtencion))
                        .ToList(), OpcionesJson),
                DiscapacidadLey21015 = Set<Consentimiento>()
                    .Where(c => c.UsuarioId == u.Id && c.Tipo == TiposConsentimiento.InclusionLaboral)
                    .OrderByDescending(c => c.FechaUtc).ThenByDescending(c => c.Id)
                    .Select(c => c.Aceptado).FirstOrDefault()
                    ? p.DiscapacidadLey21015 : null,
                RangoRentaOrden = p.PretensionRenta == null ? 0
                    : p.PretensionRenta < 500_000 ? 1
                    : p.PretensionRenta < 800_000 ? 2
                    : p.PretensionRenta < 1_200_000 ? 3
                    : p.PretensionRenta < 1_800_000 ? 4 : 5,
                RangoRenta = p.PretensionRenta == null ? "No informada"
                    : p.PretensionRenta < 500_000 ? "Menos de $500.000"
                    : p.PretensionRenta < 800_000 ? "$500.000 - $799.999"
                    : p.PretensionRenta < 1_200_000 ? "$800.000 - $1.199.999"
                    : p.PretensionRenta < 1_800_000 ? "$1.200.000 - $1.799.999" : "$1.800.000 o más",
            });
    }
}
