using Nilogistic.Entity.Catalogos;

namespace Nilogistic.DAL.Interfaces.Catalogos;

/// <summary>Lectura de catálogos maestros activos (HU-039a, HU-025).</summary>
public interface IRepositorioCatalogos
{
    /// <summary>Lista los valores activos de un catálogo activo ordenados por <c>Orden</c> y <c>Nombre</c>.</summary>
    Task<IReadOnlyList<CatalogoValor>> ListarValoresActivosAsync(
        string claveCatalogo,
        CancellationToken cancelacion = default);

    /// <summary>Comprueba si existe un valor activo perteneciente al catálogo indicado.</summary>
    Task<bool> ExisteValorActivoAsync(
        string claveCatalogo,
        Guid valorId,
        CancellationToken cancelacion = default);
}
