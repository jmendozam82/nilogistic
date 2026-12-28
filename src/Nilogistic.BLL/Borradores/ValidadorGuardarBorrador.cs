using System.Text.Json;
using FluentValidation;
using Nilogistic.DTO.Borradores;
using Nilogistic.Utility.Borradores;

namespace Nilogistic.BLL.Borradores;

/// <summary>Validación estructural de guardado automático de borradores (HU-071).</summary>
public sealed class ValidadorGuardarBorrador : AbstractValidator<GuardarBorradorRequest>
{
    public ValidadorGuardarBorrador()
    {
        RuleFor(x => x.UsuarioId)
            .NotEmpty()
            .WithMessage("El usuario autenticado es obligatorio.");

        RuleFor(x => x.ClaveFormulario)
            .NotEmpty()
            .WithMessage("La clave de formulario es obligatoria.")
            .MaximumLength(ConstantesBorradores.LongitudMaximaClave)
            .WithMessage("La clave de formulario excede la longitud máxima permitida.")
            .Must(clave => ClavesFormularioBorrador.EsPermitida(clave))
            .WithMessage("La clave de formulario no corresponde a un formulario habilitado para borradores.");

        RuleFor(x => x.VersionBase)
            .MaximumLength(ConstantesBorradores.LongitudMaximaVersionBase)
            .WithMessage("La versión base excede la longitud máxima permitida.")
            .When(x => x.VersionBase is not null);

        RuleFor(x => x.Contenido)
            .NotEmpty()
            .WithMessage("El contenido del borrador es obligatorio.")
            .Must(EsObjetoJsonValido)
            .WithMessage("El contenido del borrador debe ser un objeto JSON válido.");
    }

    private static bool EsObjetoJsonValido(string? contenido)
    {
        if (string.IsNullOrWhiteSpace(contenido))
        {
            return false;
        }

        try
        {
            using var documento = JsonDocument.Parse(contenido);
            return documento.RootElement.ValueKind == JsonValueKind.Object;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
