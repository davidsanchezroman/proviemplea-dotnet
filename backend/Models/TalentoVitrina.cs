namespace ProviEmplea.Models;

/// <summary>
/// Fila de la vista anonimizada vw_cv_ciego (solo lectura, sin clave). Es la única forma en
/// que las empresas consultan perfiles: no contiene PII ni el monto exacto de la renta.
/// </summary>
public class TalentoVitrina
{
    public string CodigoTalento { get; set; } = string.Empty;
    public string CarreraOcupacion { get; set; } = string.Empty;
    public string? ResumenLaboral { get; set; }
    public string? PortafolioUrl { get; set; }
    public string NivelEducacional { get; set; } = string.Empty;
    public int AnosExperiencia { get; set; }
    public string? CompetenciasTecnicas { get; set; }
    public string? Idiomas { get; set; }
    public string IdiomasJson { get; set; } = "[]";
    public string CursosComplementariosJson { get; set; } = "[]";
    public string AntecedentesEducacionalesJson { get; set; } = "[]";
    public string ExperienciasLaboralesJson { get; set; } = "[]";
    public bool? DiscapacidadLey21015 { get; set; }
    public int RangoRentaOrden { get; set; }
    public string RangoRenta { get; set; } = string.Empty;
}

/// <summary>Rangos de renta de la vista (RangoRentaOrden). Debe coincidir con vw_cv_ciego.</summary>
public static class RangosRenta
{
    public const int NoInformada = 0;

    /// <summary>Monto desde el que empieza cada rango 1..5.</summary>
    private static readonly decimal[] Desde = [0m, 500_000m, 800_000m, 1_200_000m, 1_800_000m];

    /// <summary>Último rango que empieza en o bajo el monto (1..5).</summary>
    public static int RangoMaximoPara(decimal rentaMaxima)
    {
        var rango = 1;
        for (var i = 1; i < Desde.Length; i++)
            if (Desde[i] <= rentaMaxima) rango = i + 1;
        return rango;
    }
}
