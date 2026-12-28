using Microsoft.EntityFrameworkCore;
using Nilogistic.DAL.Contexto;
using Nilogistic.DAL.Interfaces.Solicitudes;
using Nilogistic.Entity.Auditoria;
using Nilogistic.Entity.Legal;
using Nilogistic.Entity.Solicitudes;

namespace Nilogistic.DAL.Repositorios.Solicitudes;

/// <summary>Persistencia de solicitudes de alta en <c>app.solicitudes_alta</c> (HU-025).</summary>
public sealed class RepositorioSolicitudesAlta(NilogisticDbContext contexto) : IRepositorioSolicitudesAlta
{
    public async Task<SolicitudAlta> CrearAsync(
        SolicitudAlta solicitud,
        IReadOnlyList<AceptacionLegal> aceptaciones,
        RegistroAuditoria asiento,
        CancellationToken cancelacion = default)
    {
        await using var transaccion = await contexto.Database.BeginTransactionAsync(cancelacion);

        try
        {
            contexto.SolicitudesAlta.Add(solicitud);
            foreach (var aceptacion in aceptaciones)
            {
                contexto.Set<AceptacionLegal>().Add(aceptacion);
            }

            contexto.Set<RegistroAuditoria>().Add(asiento);
            await contexto.SaveChangesAsync(cancelacion);
            await transaccion.CommitAsync(cancelacion);

            return solicitud;
        }
        catch
        {
            await transaccion.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<SolicitudAlta?> ObtenerPorIdAsync(Guid id, CancellationToken cancelacion = default) =>
        await contexto.SolicitudesAlta
            .AsNoTracking()
            .SingleOrDefaultAsync(solicitud => solicitud.Id == id, cancelacion);
}
