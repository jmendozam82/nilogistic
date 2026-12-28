using Nilogistic.Entity.Auditoria;
using Nilogistic.Entity.Legal;
using Nilogistic.Entity.Solicitudes;

namespace Nilogistic.DAL.Interfaces.Solicitudes;

/// <summary>Persistencia transaccional de solicitudes de alta (sin eliminación, RN-001).</summary>
public interface IRepositorioSolicitudesAlta
{
    /// <summary>
    /// Persiste la solicitud de alta, las evidencias de aceptación legal y el asiento de auditoría
    /// dentro de la misma transacción.
    /// </summary>
    Task<SolicitudAlta> CrearAsync(
        SolicitudAlta solicitud,
        IReadOnlyList<AceptacionLegal> aceptaciones,
        RegistroAuditoria asiento,
        CancellationToken cancelacion = default);

    /// <summary>Obtiene una solicitud activa por su identificador o <c>null</c> si no existe.</summary>
    Task<SolicitudAlta?> ObtenerPorIdAsync(Guid id, CancellationToken cancelacion = default);
}
