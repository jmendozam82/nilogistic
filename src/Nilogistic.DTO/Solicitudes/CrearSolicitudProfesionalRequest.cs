namespace Nilogistic.DTO.Solicitudes;

/// <summary>Solicitud de alta de Cliente-Profesional (HU-025).</summary>
public sealed record CrearSolicitudProfesionalRequest(
    string? Nombres,
    string? Apellidos,
    string? Correo,
    string? Telefono,
    Guid? DepartamentoId,
    Guid? PaisId,
    Guid? AreaLogisticaId,
    string? AnosExperienciaRango,
    string? LinkedinUrl,
    string? Mensaje,
    bool AceptaTerminosYPrivacidad,
    int TerminosVersion,
    int PrivacidadVersion);
