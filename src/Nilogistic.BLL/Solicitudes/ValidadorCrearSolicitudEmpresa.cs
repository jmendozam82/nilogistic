using System.Text.RegularExpressions;
using FluentValidation;
using Nilogistic.DTO.Solicitudes;
using Nilogistic.Utility.Correo;

namespace Nilogistic.BLL.Solicitudes;

/// <summary>
/// Reglas de validación de entrada para una solicitud de alta de Cliente-Empresa (HU-026, E1..E5).
/// El RUC usa validación laxa (RN-068 / S-402); Administración lo verifica manualmente antes de aprobar.
/// </summary>
public sealed class ValidadorCrearSolicitudEmpresa : AbstractValidator<CrearSolicitudEmpresaRequest>
{
    private const int LongitudMaximaRazonSocial = 200;
    private const int LongitudMaximaContactoNombre = 150;
    private const int LongitudMaximaContactoCargo = 120;
    private const int LongitudMaximaPlan = 120;

    private static readonly Regex PatronRucLaxo = new(
        @"^(?=.*[A-Za-z0-9])[A-Za-z0-9-]{6,30}$",
        RegexOptions.CultureInvariant);

    public ValidadorCrearSolicitudEmpresa()
    {
        RuleFor(x => x.RazonSocial)
            .Must(v => !string.IsNullOrWhiteSpace(v))
            .WithMessage("Ingresa la razón social de la empresa.")
            .Must(v => v is null || v.Trim().Length <= LongitudMaximaRazonSocial)
            .WithMessage($"La razón social no puede superar {LongitudMaximaRazonSocial} caracteres.")
            .Must(ReglasComunesSolicitud.SinCaracteresDeControlLineaSimple)
            .WithMessage("La razón social contiene caracteres no permitidos.");

        RuleFor(x => x.NombreComercial)
            .Must(v => !string.IsNullOrWhiteSpace(v))
            .WithMessage("Ingresa el nombre comercial.")
            .Must(v => v is null || v.Trim().Length <= LongitudMaximaRazonSocial)
            .WithMessage($"El nombre comercial no puede superar {LongitudMaximaRazonSocial} caracteres.")
            .Must(ReglasComunesSolicitud.SinCaracteresDeControlLineaSimple)
            .WithMessage("El nombre comercial contiene caracteres no permitidos.");

        RuleFor(x => x.Ruc)
            .Must(v => !string.IsNullOrWhiteSpace(v))
            .WithMessage("Ingresa el número RUC de la empresa.")
            .Must(v => string.IsNullOrWhiteSpace(v) || PatronRucLaxo.IsMatch(v.Trim()))
            .WithMessage("El RUC debe tener entre 6 y 30 caracteres (solo letras, números y guiones).");

        RuleFor(x => x.AreaLogisticaId)
            .Must(id => id.HasValue && id.Value != Guid.Empty)
            .WithMessage("Selecciona el sector o área logística.");

        RuleFor(x => x.SitioWeb)
            .Must(v => v!.Trim().Length <= ReglasComunesSolicitud.LongitudMaximaUrl)
            .WithMessage($"El sitio web no puede superar {ReglasComunesSolicitud.LongitudMaximaUrl} caracteres.")
            .Must(EsSitioWebValido)
            .WithMessage("Escribe una URL válida para el sitio web, por ejemplo https://empresa.com.")
            .When(x => !string.IsNullOrWhiteSpace(x.SitioWeb));

        RuleFor(x => x.PlanInteres)
            .Must(v => v!.Trim().Length <= LongitudMaximaPlan)
            .WithMessage($"El plan de interés no puede superar {LongitudMaximaPlan} caracteres.")
            .Must(ReglasComunesSolicitud.SinCaracteresDeControlLineaSimple)
            .WithMessage("El plan de interés contiene caracteres no permitidos.")
            .When(x => !string.IsNullOrWhiteSpace(x.PlanInteres));

        RuleFor(x => x.ContactoNombre)
            .Must(v => !string.IsNullOrWhiteSpace(v))
            .WithMessage("Ingresa el nombre del contacto principal.")
            .Must(v => v is null || v.Trim().Length <= LongitudMaximaContactoNombre)
            .WithMessage($"El nombre del contacto no puede superar {LongitudMaximaContactoNombre} caracteres.")
            .Must(ReglasComunesSolicitud.SinCaracteresDeControlLineaSimple)
            .WithMessage("El nombre del contacto contiene caracteres no permitidos.");

        RuleFor(x => x.ContactoCargo)
            .Must(v => !string.IsNullOrWhiteSpace(v))
            .WithMessage("Ingresa el cargo del contacto principal.")
            .Must(v => v is null || v.Trim().Length <= LongitudMaximaContactoCargo)
            .WithMessage($"El cargo no puede superar {LongitudMaximaContactoCargo} caracteres.")
            .Must(ReglasComunesSolicitud.SinCaracteresDeControlLineaSimple)
            .WithMessage("El cargo contiene caracteres no permitidos.");

        RuleFor(x => x.Correo)
            .Must(v => !string.IsNullOrWhiteSpace(v))
            .WithMessage("Ingresa el correo del contacto principal.")
            .Must(v => string.IsNullOrWhiteSpace(v) || ValidadorDireccionCorreo.EsValido(v.Trim(), out _))
            .WithMessage("Escribe un correo electrónico válido, por ejemplo contacto@empresa.com.");

        RuleFor(x => x.Telefono)
            .Must(v => !string.IsNullOrWhiteSpace(v))
            .WithMessage("Ingresa el teléfono con código de país.")
            .Must(ReglasComunesSolicitud.EsTelefonoInternacionalValido)
            .WithMessage("Incluye el código de país (por ejemplo, +505 2222 0000) con entre 7 y 30 caracteres.");

        RuleFor(x => x.Mensaje)
            .Must(v => v!.Trim().Length <= ReglasComunesSolicitud.LongitudMaximaMensaje)
            .WithMessage($"El mensaje no puede superar los {ReglasComunesSolicitud.LongitudMaximaMensaje} caracteres.")
            .When(x => !string.IsNullOrWhiteSpace(x.Mensaje));
    }

    private static bool EsSitioWebValido(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return true;
        }

        var limpio = valor.Trim();
        if (limpio.Any(char.IsControl) ||
            limpio.Any(char.IsWhiteSpace) ||
            !Uri.TryCreate(limpio, UriKind.Absolute, out var uri))
        {
            return false;
        }

        var esquemaValido = string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            || string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase);

        return esquemaValido && uri.Host.Contains('.', StringComparison.Ordinal);
    }
}
