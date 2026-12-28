using Nilogistic.Entity.Catalogos;
using Nilogistic.Entity.Planes;

namespace Nilogistic.DAL.Interfaces.Catalogos;

/// <summary>Lectura de catálogos maestros y planes activos (HU-039a, HU-025, HU-026).</summary>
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

    /// <summary>Lista los planes activos para el tipo de cliente (<c>profesional</c> o <c>empresa</c>).</summary>
    Task<IReadOnlyList<Plan>> ListarPlanesActivosAsync(
        string tipoCliente,
        CancellationToken cancelacion = default);
}
