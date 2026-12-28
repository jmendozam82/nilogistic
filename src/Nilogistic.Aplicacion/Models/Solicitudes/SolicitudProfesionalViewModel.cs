using System.ComponentModel.DataAnnotations;
using Nilogistic.DTO.Catalogos;

namespace Nilogistic.Aplicacion.Models.Solicitudes;

/// <summary>Modelo de vista del formulario público de solicitud de alta de Profesional (P12, HU-025).</summary>
public sealed class SolicitudProfesionalViewModel
{
    public const int LongitudMaximaNombre = 120;
    public const int LongitudMaximaTelefono = 30;
    public const int LongitudMaximaUrl = 500;
    public const int LongitudMaximaMensaje = 500;

    [Display(Name = "Nombres")]
    public string? Nombres { get; set; }

    [Display(Name = "Apellidos")]
    public string? Apellidos { get; set; }

    [Display(Name = "Correo electrónico")]
    public string? Correo { get; set; }

    [Display(Name = "Teléfono (con código de país)")]
    public string? Telefono { get; set; }

    [Display(Name = "Departamento o ubicación")]
    public Guid? DepartamentoId { get; set; }

    [Display(Name = "Área logística de interés")]
    public Guid? AreaLogisticaId { get; set; }

    [Display(Name = "Años de experiencia")]
    public string? AnosExperienciaRango { get; set; }

    [Display(Name = "Perfil de LinkedIn (opcional)")]
    public string? LinkedinUrl { get; set; }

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

    public IReadOnlyList<string> RangosExperiencia { get; set; } = [];
}
