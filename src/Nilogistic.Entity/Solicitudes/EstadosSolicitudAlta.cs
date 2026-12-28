namespace Nilogistic.Entity.Solicitudes;

/// <summary>Estados del flujo de revisión de una solicitud de alta (Fase 5 B §3.1).</summary>
public static class EstadosSolicitudAlta
{
    public const string Pendiente = "Pendiente";

    public const string EnRevision = "EnRevision";

    public const string Aprobada = "Aprobada";

    public const string Rechazada = "Rechazada";

    public static IReadOnlyList<string> Todos { get; } = [Pendiente, EnRevision, Aprobada, Rechazada];
}
