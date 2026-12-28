using Nilogistic.DTO.Catalogos;

namespace Nilogistic.DTO.Solicitudes;

/// <summary>
/// Datos iniciales para renderizar el formulario público de alta de Cliente-Empresa
/// (catálogos de HU-039a, planes empresa de app.planes y versiones legales vigentes de HU-032).
/// </summary>
public sealed record DatosFormularioEmpresaResponse(
    IReadOnlyList<CatalogoValorResponse> AreasLogisticas,
    IReadOnlyList<CatalogoValorResponse> Ubicaciones,
    IReadOnlyList<PlanInteresResponse> PlanesEmpresa,
    Guid? TerminosId,
    int? TerminosVersion,
    Guid? PrivacidadId,
    int? PrivacidadVersion,
    bool DocumentosLegalesDisponibles,
    bool TieneCatalogosProvisionales);
