namespace Nilogistic.DTO.Solicitudes;

/// <summary>Cuerpo JSON para enviar una solicitud de alta de Cliente-Empresa vía API (HU-026).</summary>
public sealed record CrearSolicitudEmpresaApiRequest(
    string? RazonSocial,
    string? NombreComercial,
    string? Ruc,
    Guid? AreaLogisticaId,
    Guid? DepartamentoId,
    string? SitioWeb,
    string? PlanInteres,
    string? ContactoNombre,
    string? ContactoCargo,
    string? Correo,
    string? Telefono,
    string? Mensaje,
    bool AceptaTerminosYPrivacidad,
    int TerminosVersion,
    int PrivacidadVersion,
    string? TokenAntiBot);
