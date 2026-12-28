using Nilogistic.DTO.Borradores;

namespace Nilogistic.BLL.Interfaces;

/// <summary>Operaciones de guardado automático, recuperación, descarte y limpieza de borradores (HU-071).</summary>
public interface IServicioBorradores
{
    Task<ResultadoGuardarBorradorResponse> GuardarAsync(
        GuardarBorradorRequest solicitud,
        CancellationToken cancelacion = default);

    Task<BorradorResponse?> ObtenerAsync(
        Guid usuarioId,
        string claveFormulario,
        Guid? entidadId = null,
        string? versionActual = null,
        CancellationToken cancelacion = default);

    Task<bool> DescartarAsync(
        Guid usuarioId,
        string claveFormulario,
        Guid? entidadId = null,
        CancellationToken cancelacion = default);

    Task<int> LimpiarExpiradosAsync(CancellationToken cancelacion = default);
}
