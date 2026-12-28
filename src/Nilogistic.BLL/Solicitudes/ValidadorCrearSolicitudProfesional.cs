using System.Text.RegularExpressions;
using FluentValidation;
using Nilogistic.DTO.Solicitudes;
using Nilogistic.Utility.Correo;

namespace Nilogistic.BLL.Solicitudes;

/// <summary>
/// Reglas de validación de entrada para una solicitud de alta de Cliente-Profesional (HU-025, E2).
/// </summary>
public sealed class ValidadorCrearSolicitudProfesional : AbstractValidator<CrearSolicitudProfesionalRequest>
{
    private const int LongitudMaximaNombre = 120;
    private const int LongitudMaximaTelefono = 30;
    private const int LongitudMaximaUrl = 500;
    private const int LongitudMaximaMensaje = 500;

    private static readonly Regex PatronTelefono = new(
        @"^\+[0-9][0-9\s\-()]{6,28}$",
        RegexOptions.CultureInvariant);

    public ValidadorCrearSolicitudProfesional()
    {
        RuleFor(x => x.Nombres)
            .Must(v => !string.IsNullOrWhiteSpace(v))
            .WithMessage("Ingresa tus nombres.")
            .Must(v => v is null || v.Trim().Length <= LongitudMaximaNombre)
            .WithMessage($"Los nombres no pueden superar {LongitudMaximaNombre} caracteres.")
            .Must(SinCaracteresDeControlLineaSimple)
            .WithMessage("Los nombres contienen caracteres no permitidos.");

        RuleFor(x => x.Apellidos)
            .Must(v => !string.IsNullOrWhiteSpace(v))
            .WithMessage("Ingresa tus apellidos.")
            .Must(v => v is null || v.Trim().Length <= LongitudMaximaNombre)
            .WithMessage($"Los apellidos no pueden superar {LongitudMaximaNombre} caracteres.")
            .Must(SinCaracteresDeControlLineaSimple)
            .WithMessage("Los apellidos contienen caracteres no permitidos.");

        RuleFor(x => x.Correo)
            .Must(v => !string.IsNullOrWhiteSpace(v))
            .WithMessage("Ingresa tu correo electrónico.")
            .Must(v => string.IsNullOrWhiteSpace(v) || ValidadorDireccionCorreo.EsValido(v.Trim(), out _))
            .WithMessage("Escribe un correo electrónico válido, por ejemplo nombre@empresa.com.");

        RuleFor(x => x.Telefono)
            .Must(v => !string.IsNullOrWhiteSpace(v))
            .WithMessage("Ingresa tu teléfono con código de país.")
            .Must(EsTelefonoInternacionalValido)
            .WithMessage("Incluye el código de país (por ejemplo, +505 8888 8888) con entre 7 y 30 caracteres.");

        RuleFor(x => x.DepartamentoId)
            .Must((solicitud, departamentoId) =>
                (departamentoId.HasValue && departamentoId.Value != Guid.Empty) ||
                (solicitud.PaisId.HasValue && solicitud.PaisId.Value != Guid.Empty))
            .WithMessage("Selecciona tu ubicación o departamento.");

        RuleFor(x => x.AreaLogisticaId)
            .Must(id => id.HasValue && id.Value != Guid.Empty)
            .WithMessage("Selecciona tu área logística de interés.");

        RuleFor(x => x.AnosExperienciaRango)
            .Must(v => !string.IsNullOrWhiteSpace(v))
            .WithMessage("Selecciona tus años de experiencia.")
            .Must(v => string.IsNullOrWhiteSpace(v) ||
                       RangosExperienciaProfesional.Todos.Contains(v.Trim(), StringComparer.Ordinal))
            .WithMessage("Selecciona un rango de experiencia válido.");

        RuleFor(x => x.LinkedinUrl)
            .Must(v => v!.Trim().Length <= LongitudMaximaUrl)
            .WithMessage($"El enlace de LinkedIn no puede superar {LongitudMaximaUrl} caracteres.")
            .Must(EsUrlLinkedInValida)
            .WithMessage("Escribe un enlace válido de LinkedIn que comience con https://linkedin.com/...")
            .When(x => !string.IsNullOrWhiteSpace(x.LinkedinUrl));

        RuleFor(x => x.Mensaje)
            .Must(v => v!.Trim().Length <= LongitudMaximaMensaje)
            .WithMessage($"El mensaje no puede superar los {LongitudMaximaMensaje} caracteres.")
            .When(x => !string.IsNullOrWhiteSpace(x.Mensaje));
    }

    private static bool SinCaracteresDeControlLineaSimple(string? valor) =>
        valor is null || !valor.Any(char.IsControl);

    private static bool EsTelefonoInternacionalValido(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return true;
        }

        var limpio = valor.Trim();
        if (limpio.Length < 7 || limpio.Length > LongitudMaximaTelefono || !PatronTelefono.IsMatch(limpio))
        {
            return false;
        }

        var digitos = limpio.Count(char.IsDigit);
        return digitos >= 7;
    }

    private static bool EsUrlLinkedInValida(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return true;
        }

        var limpio = valor.Trim();
        if (limpio.Any(char.IsControl) ||
            !Uri.TryCreate(limpio, UriKind.Absolute, out var uri) ||
            !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var host = uri.Host;
        return string.Equals(host, "linkedin.com", StringComparison.OrdinalIgnoreCase)
               || host.EndsWith(".linkedin.com", StringComparison.OrdinalIgnoreCase);
    }
}
