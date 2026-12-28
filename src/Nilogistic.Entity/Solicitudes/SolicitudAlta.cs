using System.Net;
using Nilogistic.Entity.Comunes;

namespace Nilogistic.Entity.Solicitudes;

/// <summary>
/// Solicitud de alta de Cliente-Profesional (HU-025) o Cliente-Empresa (HU-026), Fase 5 B §3.1.
/// Hereda <see cref="EntidadBase"/> para trazabilidad temporal y soft delete (RN-001).
/// </summary>
public sealed class SolicitudAlta : EntidadBase
{
    public string Tipo { get; set; } = TiposSolicitudAlta.Profesional;

    public string Estado { get; set; } = EstadosSolicitudAlta.Pendiente;

    public string? Nombres { get; set; }

    public string? Apellidos { get; set; }

    public string Correo { get; set; } = string.Empty;

    public string Telefono { get; set; } = string.Empty;

    public Guid? PaisId { get; set; }

    public Guid? DepartamentoId { get; set; }

    public Guid AreaLogisticaId { get; set; }

    public string? AnosExperienciaRango { get; set; }

    public string? LinkedinUrl { get; set; }

    public string? Mensaje { get; set; }

    public string? RazonSocial { get; set; }

    public string? NombreComercial { get; set; }

    public string? Ruc { get; set; }

    public bool RucVerificado { get; set; }

    public string? ContactoNombre { get; set; }

    public string? ContactoCargo { get; set; }

    public string? SitioWeb { get; set; }

    public string? PlanInteres { get; set; }

    public Guid TerminosId { get; set; }

    public Guid PrivacidadId { get; set; }

    public DateTime AceptadoUtc { get; set; }

    [NoAuditar]
    public IPAddress IpAceptacion { get; set; } = IPAddress.None;

    public Guid? RevisorId { get; set; }

    public DateTime? RevisadoUtc { get; set; }

    public string? MotivoRechazo { get; set; }

    public string? NotaInterna { get; set; }

    public Guid? UsuarioCreadoId { get; set; }

    public Guid? OrganizacionCreadaId { get; set; }
}
