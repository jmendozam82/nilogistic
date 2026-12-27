using Microsoft.EntityFrameworkCore;
using Nilogistic.DAL.Contexto;
using Nilogistic.DAL.Interfaces.Identidad;
using Nilogistic.DAL.Mapeos;
using Nilogistic.Entity.Auditoria;
using Nilogistic.Entity.Identidad;

namespace Nilogistic.DAL.Repositorios.Identidad;

/// <summary>
/// Repositorio de usuarios (HU-014 A3). Sin lógica de negocio: consulta por correo normalizado y
/// anota el último acceso por orden de la BLL. Las búsquedas ignoran el filtro de soft delete
/// porque la decide la BLL (E3: cuenta inactiva, mismo mensaje genérico).
/// </summary>
public sealed class RepositorioUsuarios(NilogisticDbContext contexto)
    : RepositorioBase<Usuario>(contexto), IRepositorioUsuarios
{
    private IQueryable<Usuario> ConsultaSinSoftDelete() =>
        Contexto.Set<Usuario>().IgnoreQueryFilters([ConfiguracionEntidadBase.NombreFiltroSoftDelete]);

    public Task<Usuario?> ObtenerPorCorreoNormalizadoAsync(
        string correoNormalizado,
        CancellationToken cancelacion = default) =>
        ConsultaSinSoftDelete()
            .FirstOrDefaultAsync(usuario => usuario.CorreoNormalizado == correoNormalizado, cancelacion);

    public async Task<bool> RegistrarUltimoAccesoAsync(
        Guid usuarioId,
        DateTime momentoUtc,
        RegistroAuditoria asiento,
        CancellationToken cancelacion = default)
    {
        await using var transaccion = await Contexto.Database.BeginTransactionAsync(cancelacion);

        var filas = await Contexto.Database.ExecuteSqlInterpolatedAsync($"""
            update identidad.usuarios
            set ultimo_acceso_utc = {momentoUtc},
                intentos_fallidos = 0,
                intentos_ventana_inicio_utc = null,
                bloqueo_fin_utc = case
                    when bloqueo_fin_utc is not null and bloqueo_fin_utc <= {momentoUtc} then null
                    else bloqueo_fin_utc
                end,
                actualizado_utc = {momentoUtc}
            where id = {usuarioId}
            """, cancelacion);

        if (filas == 0)
        {
            return false;
        }

        Contexto.Set<RegistroAuditoria>().Add(asiento);
        await Contexto.SaveChangesAsync(cancelacion);
        await transaccion.CommitAsync(cancelacion);
        return true;
    }

    public async Task<Usuario?> IncrementarIntentoFallidoAsync(
        Guid usuarioId,
        DateTime ahoraUtc,
        TimeSpan ventana,
        CancellationToken cancelacion = default)
    {
        var inicioVentana = ahoraUtc - ventana;

        var filas = await Contexto.Set<Usuario>()
            .FromSqlInterpolated($"""
                update identidad.usuarios
                set intentos_fallidos = case
                        when intentos_ventana_inicio_utc is null
                             or intentos_ventana_inicio_utc <= {inicioVentana} then 1
                        else intentos_fallidos + 1
                    end,
                    intentos_ventana_inicio_utc = case
                        when intentos_ventana_inicio_utc is null
                             or intentos_ventana_inicio_utc <= {inicioVentana} then {ahoraUtc}
                        else intentos_ventana_inicio_utc
                    end,
                    bloqueo_fin_utc = case
                        when bloqueo_fin_utc is not null and bloqueo_fin_utc <= {ahoraUtc} then null
                        else bloqueo_fin_utc
                    end,
                    actualizado_utc = {ahoraUtc}
                where id = {usuarioId}
                  and activo
                  and cuenta_activada_utc is not null
                  and bloqueo_habilitado
                  and (bloqueo_fin_utc is null or bloqueo_fin_utc <= {ahoraUtc})
                returning *
                """)
            .IgnoreQueryFilters([ConfiguracionEntidadBase.NombreFiltroSoftDelete])
            .AsNoTracking()
            .ToListAsync(cancelacion);

        return filas.Count > 0 ? filas[0] : null;
    }

    public async Task<bool> FijarBloqueoAsync(
        Guid usuarioId,
        DateTime ahoraUtc,
        DateTime finBloqueoUtc,
        RegistroAuditoria asiento,
        CancellationToken cancelacion = default)
    {
        await using var transaccion = await Contexto.Database.BeginTransactionAsync(cancelacion);

        var filas = await Contexto.Database.ExecuteSqlInterpolatedAsync($"""
            update identidad.usuarios
            set bloqueo_fin_utc = {finBloqueoUtc},
                actualizado_utc = {ahoraUtc}
            where id = {usuarioId}
              and bloqueo_habilitado
              and (bloqueo_fin_utc is null or bloqueo_fin_utc <= {ahoraUtc})
            """, cancelacion);

        if (filas == 0)
        {
            return false;
        }

        Contexto.Set<RegistroAuditoria>().Add(asiento);
        await Contexto.SaveChangesAsync(cancelacion);
        await transaccion.CommitAsync(cancelacion);
        return true;
    }

    public async Task<bool> DesbloquearAsync(
        Guid usuarioId,
        DateTime ahoraUtc,
        RegistroAuditoria asiento,
        CancellationToken cancelacion = default)
    {
        await using var transaccion = await Contexto.Database.BeginTransactionAsync(cancelacion);

        var filas = await Contexto.Database.ExecuteSqlInterpolatedAsync($"""
            update identidad.usuarios
            set bloqueo_fin_utc = null,
                intentos_fallidos = 0,
                intentos_ventana_inicio_utc = null,
                actualizado_utc = {ahoraUtc}
            where id = {usuarioId}
            """, cancelacion);

        if (filas == 0)
        {
            return false;
        }

        Contexto.Set<RegistroAuditoria>().Add(asiento);
        await Contexto.SaveChangesAsync(cancelacion);
        await transaccion.CommitAsync(cancelacion);
        return true;
    }
}
