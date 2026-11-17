using ProviEmplea.Data;
using ProviEmplea.Models;

namespace ProviEmplea.Api.Tests.Soporte;

public static class DatosPrueba
{
    /// <summary>Crea la región y dos comunas; devuelve el Id de Providencia.</summary>
    public static int SembrarComunas(ApplicationDbContext db)
    {
        var region = new Region { Nombre = "Metropolitana de Santiago" };
        var providencia = new Comuna { Nombre = "Providencia", EsProvidencia = true, Region = region };
        db.Comunas.AddRange(
            new Comuna { Nombre = "Ñuñoa", Region = region },
            providencia,
            new Comuna { Nombre = "Las Condes", Region = region });
        db.SaveChanges();
        return providencia.Id;
    }
}
