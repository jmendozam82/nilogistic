namespace Nilogistic.DTO.Solicitudes;

/// <summary>Resultado del intento de envío de una solicitud de alta (HU-025).</summary>
public enum EstadoRegistroSolicitud
{
    Creada,
    ValidacionFallida,
    ConsentimientoRequerido,
    VersionLegalObsoleta,
    SinDocumentosLegales
}
