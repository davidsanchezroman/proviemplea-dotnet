namespace ProviEmplea.Models;

/// <summary>Identificador anónimo del perfil en la vitrina. Mismo formato que vw_cv_ciego.</summary>
public static class CodigoTalento
{
    public static string Formatear(int perfilId) => $"TAL-{perfilId:D6}";
}
