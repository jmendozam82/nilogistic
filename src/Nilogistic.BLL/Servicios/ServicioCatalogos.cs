using Nilogistic.BLL.Interfaces;
using Nilogistic.DAL.Interfaces.Catalogos;
using Nilogistic.DTO.Catalogos;

namespace Nilogistic.BLL.Servicios;

/// <summary>Servicio de consulta de catálogos maestros (HU-039a, HU-025).</summary>
public sealed class ServicioCatalogos(IRepositorioCatalogos repositorio) : IServicioCatalogos
{
    public async Task<IReadOnlyList<CatalogoValorResponse>> ListarValoresActivosAsync(
        string claveCatalogo,
        CancellationToken cancelacion = default)
    {
        if (string.IsNullOrWhiteSpace(claveCatalogo))
        {
            return [];
        }

        var valores = await repositorio.ListarValoresActivosAsync(claveCatalogo.Trim(), cancelacion);
        return valores
            .Select(v => new CatalogoValorResponse(
                v.Id,
                claveCatalogo.Trim(),
                v.PadreId,
                v.Nombre,
                v.Orden,
                v.Provisional))
            .ToArray();
    }
}
