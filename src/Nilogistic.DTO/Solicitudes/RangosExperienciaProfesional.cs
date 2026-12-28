namespace Nilogistic.DTO.Solicitudes;

/// <summary>
/// Catálogo cerrado temporal de rangos de experiencia profesional mientras HU-061 no lo administre
/// dinámicamente (HU-025 SUP-9).
/// </summary>
public static class RangosExperienciaProfesional
{
    public const string MenosDeUnAno = "Menos de 1 año";
    public const string UnoATresAnos = "1 a 3 años";
    public const string CuatroASieteAnos = "4 a 7 años";
    public const string OchoADoceAnos = "8 a 12 años";
    public const string MasDeDoceAnos = "Más de 12 años";

    public static IReadOnlyList<string> Todos { get; } =
    [
        MenosDeUnAno,
        UnoATresAnos,
        CuatroASieteAnos,
        OchoADoceAnos,
        MasDeDoceAnos
    ];
}
