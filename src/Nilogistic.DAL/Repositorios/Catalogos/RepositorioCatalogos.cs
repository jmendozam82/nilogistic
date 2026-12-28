using Microsoft.EntityFrameworkCore;
using Nilogistic.DAL.Contexto;
using Nilogistic.DAL.Interfaces.Catalogos;
using Nilogistic.Entity.Catalogos;
using Nilogistic.Entity.Planes;

namespace Nilogistic.DAL.Repositorios.Catalogos;

/// <summary>Acceso a catálogos maestros y planes activos desde PostgreSQL (sin lógica de negocio).</summary>
public sealed class RepositorioCatalogos(NilogisticDbContext contexto) : IRepositorioCatalogos
{
    public async Task<IReadOnlyList<CatalogoValor>> ListarValoresActivosAsync(
        string claveCatalogo,
        CancellationToken cancelacion = default) =>
        await (
            from valor in contexto.CatalogoValores.AsNoTracking()
            join catalogo in contexto.Catalogos.AsNoTracking()
                on valor.CatalogoId equals catalogo.Id
            where catalogo.Clave == claveCatalogo
            orderby valor.Orden, valor.Nombre
            select valor)
            .ToListAsync(cancelacion);

    public async Task<bool> ExisteValorActivoAsync(
        string claveCatalogo,
        Guid valorId,
        CancellationToken cancelacion = default) =>
        await (
            from valor in contexto.CatalogoValores.AsNoTracking()
            join catalogo in contexto.Catalogos.AsNoTracking()
                on valor.CatalogoId equals catalogo.Id
            where catalogo.Clave == claveCatalogo && valor.Id == valorId
            select valor.Id)
            .AnyAsync(cancelacion);

    public async Task<IReadOnlyList<Plan>> ListarPlanesActivosAsync(
        string tipoCliente,
        CancellationToken cancelacion = default) =>
        await contexto.Planes
            .AsNoTracking()
            .Where(plan => plan.TipoCliente == tipoCliente)
            .OrderBy(plan => plan.Orden)
            .ThenBy(plan => plan.Nombre)
            .ToListAsync(cancelacion);
}
