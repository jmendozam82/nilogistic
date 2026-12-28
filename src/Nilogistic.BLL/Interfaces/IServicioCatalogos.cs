using Nilogistic.DTO.Catalogos;

namespace Nilogistic.BLL.Interfaces;

/// <summary>Lectura de catálogos maestros activos (HU-039a, HU-025).</summary>
public interface IServicioCatalogos
{
    /// <summary>Devuelve los valores activos del catálogo indicado, ordenados para mostrar en UI.</summary>
    Task<IReadOnlyList<CatalogoValorResponse>> ListarValoresActivosAsync(
        string claveCatalogo,
        CancellationToken cancelacion = default);
}
