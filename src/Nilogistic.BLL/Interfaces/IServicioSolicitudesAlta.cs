using Nilogistic.DTO.Solicitudes;

namespace Nilogistic.BLL.Interfaces;

/// <summary>Orquestación de solicitudes públicas de alta (HU-025 / HU-026, FT-020).</summary>
public interface IServicioSolicitudesAlta
{
    /// <summary>Obtiene catálogos y versiones legales vigentes para el formulario de Profesional.</summary>
    Task<DatosFormularioProfesionalResponse> ObtenerDatosFormularioProfesionalAsync(
        CancellationToken cancelacion = default);

    /// <summary>
    /// Valida, persiste en estado <c>Pendiente</c>, registra consentimiento legal, audita y encola
    /// correos para una solicitud de alta de Cliente-Profesional.
    /// </summary>
    Task<ResultadoSolicitudAltaResponse> CrearSolicitudProfesionalAsync(
        CrearSolicitudProfesionalRequest solicitud,
        CancellationToken cancelacion = default);
}
