namespace Nilogistic.DTO.Solicitudes;

/// <summary>Resultado tipado de la creación de una solicitud de alta (HU-025).</summary>
public sealed record ResultadoSolicitudAltaResponse(
    EstadoRegistroSolicitud Estado,
    Guid? SolicitudId,
    string? Mensaje,
    IReadOnlyList<ErrorCampoDto> Errores,
    int? TerminosVersionVigente = null,
    int? PrivacidadVersionVigente = null);
