using System.Text.RegularExpressions;

namespace Nilogistic.BLL.Solicitudes;

/// <summary>Reglas de validación compartidas entre solicitudes de Profesional y Empresa (HU-025, HU-026).</summary>
internal static class ReglasComunesSolicitud
{
    public const int LongitudMaximaTelefono = 30;
    public const int LongitudMaximaUrl = 500;
    public const int LongitudMaximaMensaje = 500;

    private static readonly Regex PatronTelefono = new(
        @"^\+[0-9][0-9\s\-()]{6,28}$",
        RegexOptions.CultureInvariant);

    public static bool SinCaracteresDeControlLineaSimple(string? valor) =>
        valor is null || !valor.Any(char.IsControl);

    public static bool EsTelefonoInternacionalValido(string? valor)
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

        return limpio.Count(char.IsDigit) >= 7;
    }
}
