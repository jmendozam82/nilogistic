namespace Nilogistic.DTO.Solicitudes;

/// <summary>Solicitud de alta de Cliente-Empresa (HU-026).</summary>
public sealed record CrearSolicitudEmpresaRequest(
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
    int PrivacidadVersion);
