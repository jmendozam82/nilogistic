using Nilogistic.Entity.Borradores;

namespace Nilogistic.DAL.Interfaces.Borradores;

/// <summary>Persistencia de borradores automáticos en <c>app.borradores</c> (HU-071, DB-1).</summary>
public interface IRepositorioBorradores
{
    Task<Borrador> GuardarAsync(Borrador borrador, CancellationToken cancelacion = default);

    Task<Borrador?> ObtenerAsync(
        Guid usuarioId,
        string claveFormulario,
        Guid? entidadId,
        CancellationToken cancelacion = default);

    Task<bool> DescartarAsync(
        Guid usuarioId,
        string claveFormulario,
        Guid? entidadId,
        CancellationToken cancelacion = default);

    Task<int> LimpiarExpiradosAsync(DateTime ahoraUtc, CancellationToken cancelacion = default);
}
