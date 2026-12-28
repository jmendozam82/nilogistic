namespace Nilogistic.Entity.Solicitudes;

/// <summary>Tipos admitidos para una solicitud de alta (Fase 5 B §3.1).</summary>
public static class TiposSolicitudAlta
{
    public const string Profesional = "Profesional";

    public const string Empresa = "Empresa";

    public static IReadOnlyList<string> Todos { get; } = [Profesional, Empresa];
}
