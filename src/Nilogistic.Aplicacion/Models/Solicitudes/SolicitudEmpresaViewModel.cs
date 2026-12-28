using System.ComponentModel.DataAnnotations;
using Nilogistic.DTO.Catalogos;
using Nilogistic.DTO.Solicitudes;

namespace Nilogistic.Aplicacion.Models.Solicitudes;

/// <summary>Modelo de vista del formulario público de solicitud de alta de Empresa (P13, HU-026).</summary>
public sealed class SolicitudEmpresaViewModel
{
    public const int LongitudMaximaRazonSocial = 200;
    public const int LongitudMaximaRuc = 30;
    public const int LongitudMaximaContactoNombre = 150;
    public const int LongitudMaximaContactoCargo = 120;
    public const int LongitudMaximaTelefono = 30;
    public const int LongitudMaximaUrl = 500;
    public const int LongitudMaximaMensaje = 500;

    [Display(Name = "Razón social")]
    public string? RazonSocial { get; set; }

    [Display(Name = "Nombre comercial")]
    public string? NombreComercial { get; set; }

    [Display(Name = "RUC")]
    public string? Ruc { get; set; }

    [Display(Name = "Sector o área logística")]
    public Guid? AreaLogisticaId { get; set; }

    [Display(Name = "Departamento o ubicación (opcional)")]
    public Guid? DepartamentoId { get; set; }

    [Display(Name = "Sitio web (opcional)")]
    public string? SitioWeb { get; set; }

    [Display(Name = "Plan de interés (opcional)")]
    public string? PlanInteres { get; set; }

    [Display(Name = "Nombre del contacto principal")]
    public string? ContactoNombre { get; set; }

    [Display(Name = "Cargo del contacto principal")]
    public string? ContactoCargo { get; set; }

    [Display(Name = "Correo electrónico del contacto")]
    public string? Correo { get; set; }

    [Display(Name = "Teléfono (con código de país)")]
    public string? Telefono { get; set; }

    [Display(Name = "Mensaje adicional (opcional)")]
    public string? Mensaje { get; set; }

    [Display(Name = "Términos y Política de privacidad")]
    public bool AceptaTerminosYPrivacidad { get; set; }

    public int TerminosVersion { get; set; }

    public int PrivacidadVersion { get; set; }

    public bool DocumentosLegalesDisponibles { get; set; }

    public bool TieneCatalogosProvisionales { get; set; }

    public IReadOnlyList<CatalogoValorResponse> AreasLogisticas { get; set; } = [];

    public IReadOnlyList<CatalogoValorResponse> Ubicaciones { get; set; } = [];

    public IReadOnlyList<PlanInteresResponse> PlanesEmpresa { get; set; } = [];
}
