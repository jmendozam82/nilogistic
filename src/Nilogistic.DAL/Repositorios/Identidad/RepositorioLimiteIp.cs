using Microsoft.EntityFrameworkCore;
using Nilogistic.DAL.Contexto;
using Nilogistic.DAL.Interfaces.Identidad;
using Nilogistic.Entity.Identidad;

namespace Nilogistic.DAL.Repositorios.Identidad;

public sealed class RepositorioLimiteIp(NilogisticDbContext contexto) : IRepositorioLimiteIp
{
    public Task<LimiteIp?> ConsultarAsync(string ipGrupo, CancellationToken cancelacion = default) =>
        contexto.Set<LimiteIp>()
            .AsNoTracking()
            .FirstOrDefaultAsync(origen => origen.IpGrupo == ipGrupo, cancelacion);

    public async Task<LimiteIp> RegistrarFalloAsync(
        string ipGrupo,
        DateTime ahoraUtc,
        TimeSpan ventana,
        CancellationToken cancelacion = default)
    {
        var inicioVentana = ahoraUtc - ventana;

        var filas = await contexto.Set<LimiteIp>()
            .FromSqlInterpolated($"""
                insert into identidad.limite_ip
                    (ip_grupo, ventana_inicio_utc, fallidos, desafio_requerido, bloqueo_hasta_utc)
                values ({ipGrupo}::cidr, {ahoraUtc}, 1, false, null)
                on conflict (ip_grupo) do update
                set ventana_inicio_utc = case
                        when identidad.limite_ip.ventana_inicio_utc <= {inicioVentana} then {ahoraUtc}
                        else identidad.limite_ip.ventana_inicio_utc
                    end,
                    fallidos = case
                        when identidad.limite_ip.ventana_inicio_utc <= {inicioVentana} then 1
                        else identidad.limite_ip.fallidos + 1
                    end,
                    desafio_requerido = case
                        when identidad.limite_ip.ventana_inicio_utc <= {inicioVentana} then false
                        else identidad.limite_ip.desafio_requerido
                    end,
                    bloqueo_hasta_utc = case
                        when identidad.limite_ip.bloqueo_hasta_utc is not null
                             and identidad.limite_ip.bloqueo_hasta_utc <= {ahoraUtc} then null
                        else identidad.limite_ip.bloqueo_hasta_utc
                    end
                returning *
                """)
            .AsNoTracking()
            .ToListAsync(cancelacion);

        return filas[0];
    }

    public async Task<bool> AplicarEstadoAsync(
        string ipGrupo,
        DateTime ahoraUtc,
        bool desafioRequerido,
        DateTime? bloqueoHastaUtc,
        bool soloSiNoBloqueado,
        CancellationToken cancelacion = default)
    {
        var filas = await contexto.Database.ExecuteSqlInterpolatedAsync($"""
            update identidad.limite_ip
            set desafio_requerido = {desafioRequerido} or desafio_requerido,
                bloqueo_hasta_utc = coalesce(bloqueo_hasta_utc, {bloqueoHastaUtc})
            where ip_grupo = {ipGrupo}::cidr
              and (not {soloSiNoBloqueado}
                   or bloqueo_hasta_utc is null
                   or bloqueo_hasta_utc <= {ahoraUtc})
            """, cancelacion);

        return filas > 0;
    }
}
