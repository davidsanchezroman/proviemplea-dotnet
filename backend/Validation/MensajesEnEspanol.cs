using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace ProviEmplea.Validation;

/// <summary>
/// Mensajes en español para los errores que arma ASP.NET y no los DTO: un valor con formato
/// inválido (por ejemplo "" en un número o en una fecha), un JSON mal formado, el cuerpo ausente
/// y el [Required] implícito de los tipos no anulables. Sin esto la API responde con el texto en
/// inglés de .NET y el front lo muestra tal cual.
/// </summary>
public static class MensajesEnEspanol
{
    public const string FormatoInvalido = "Uno de los datos enviados no tiene el formato esperado.";
    public const string Obligatorio = "Falta un dato obligatorio.";

    public static void Configurar(MvcOptions opciones)
    {
        var m = opciones.ModelBindingMessageProvider;
        m.SetAttemptedValueIsInvalidAccessor((_, _) => FormatoInvalido);
        m.SetNonPropertyAttemptedValueIsInvalidAccessor(_ => FormatoInvalido);
        m.SetUnknownValueIsInvalidAccessor(_ => FormatoInvalido);
        m.SetNonPropertyUnknownValueIsInvalidAccessor(() => FormatoInvalido);
        m.SetValueIsInvalidAccessor(_ => FormatoInvalido);
        m.SetValueMustBeANumberAccessor(_ => FormatoInvalido);
        m.SetNonPropertyValueMustBeANumberAccessor(() => FormatoInvalido);
        m.SetMissingBindRequiredValueAccessor(_ => Obligatorio);
        m.SetMissingKeyOrValueAccessor(() => Obligatorio);
        m.SetMissingRequestBodyRequiredValueAccessor(() => "Faltan los datos de la solicitud.");
        m.SetValueMustNotBeNullAccessor(_ => Obligatorio);
        opciones.ModelMetadataDetailsProviders.Add(new RequeridoImplicito());
    }

    // Un JSON que no se puede leer deja un error con la excepción y sin texto, y al responder
    // ASP.NET le pone "The input was not valid.". Se reemplaza en la respuesta automática del 400.
    public static void Configurar(ApiBehaviorOptions opciones)
    {
        var responder = opciones.InvalidModelStateResponseFactory;
        opciones.InvalidModelStateResponseFactory = contexto =>
        {
            foreach (var errores in contexto.ModelState.Values.Select(v => v.Errors))
                for (var i = 0; i < errores.Count; i++)
                    if (errores[i].Exception is not null)
                        errores[i] = new ModelError(FormatoInvalido);
            return responder(contexto);
        };
    }

    // El [Required] implícito (parámetros y propiedades no anulables) no tiene ErrorMessage.
    private sealed class RequeridoImplicito : IValidationMetadataProvider
    {
        public void CreateValidationMetadata(ValidationMetadataProviderContext context)
        {
            foreach (var requerido in context.ValidationMetadata.ValidatorMetadata.OfType<RequiredAttribute>())
                requerido.ErrorMessage ??= Obligatorio;
        }
    }
}
