using System.ComponentModel.DataAnnotations;
using System.Reflection;
using ProviEmplea.DTOs;

namespace ProviEmplea.Api.Tests.Validation;

public class MensajesValidacionTests
{
    // Un atributo sin ErrorMessage responde con el texto por defecto de .NET, en inglés y con el
    // nombre técnico del campo ("The field Telefono must be a string with a maximum length of 20."),
    // y el front lo muestra tal cual. Se revisa el mensaje que de verdad se genera: los atributos
    // propios (Run, RutEmpresa) lo fijan en su constructor.
    [Fact]
    public void Todo_atributo_de_validacion_de_los_DTO_tiene_mensaje_en_espanol()
    {
        var sinMensaje =
            from tipo in typeof(LoginDto).Assembly.GetTypes()
            where tipo.Namespace == typeof(LoginDto).Namespace
            // Propiedades y parámetros de constructor ([param: Required] en los record posicionales).
            from miembro in tipo.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Select(p => (Nombre: p.Name, Atributos: p.GetCustomAttributes<ValidationAttribute>()))
                .Concat(tipo.GetConstructors().SelectMany(c => c.GetParameters())
                    .Select(p => (Nombre: p.Name!, Atributos: p.GetCustomAttributes<ValidationAttribute>())))
            from attr in miembro.Atributos
            where attr is not DataTypeAttribute // solo describe el campo, nunca falla
            let mensaje = attr.FormatErrorMessage("§campo§")
            where mensaje.Contains("§campo§") || mensaje.StartsWith("The ")
            select $"{tipo.Name}.{miembro.Nombre} [{attr.GetType().Name.Replace("Attribute", "")}]";

        var lista = sinMensaje.ToList();
        Assert.True(lista.Count == 0, "Atributos con el mensaje por defecto de .NET:\n" + string.Join("\n", lista));
    }
}
