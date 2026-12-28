using Nilogistic.DTO.Catalogos;

namespace Nilogistic.DTO.Solicitudes;

/// <summary>
/// Datos iniciales necesarios para renderizar el formulario público de alta de Profesional
/// (catálogos de HU-039a y versiones legales vigentes de HU-032).
/// </summary>
public sealed record DatosFormularioProfesionalResponse(
    IReadOnlyList<CatalogoValorResponse> AreasLogisticas,
    IReadOnlyList<CatalogoValorResponse> Ubicaciones,
    IReadOnlyList<string> RangosExperiencia,
    Guid? TerminosId,
    int? TerminosVersion,
    Guid? PrivacidadId,
    int? PrivacidadVersion,
    bool DocumentosLegalesDisponibles,
    bool TieneCatalogosProvisionales);
