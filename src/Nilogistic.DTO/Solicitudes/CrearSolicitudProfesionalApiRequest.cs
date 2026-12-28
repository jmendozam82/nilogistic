namespace Nilogistic.DTO.Solicitudes;

/// <summary>Cuerpo JSON para enviar una solicitud de alta de Cliente-Profesional vía API (HU-025).</summary>
public sealed record CrearSolicitudProfesionalApiRequest(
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
    int PrivacidadVersion,
    string? TokenAntiBot);
