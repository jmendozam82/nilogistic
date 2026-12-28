using Microsoft.EntityFrameworkCore;
using Nilogistic.DAL.Contexto;
using Nilogistic.DAL.Interfaces.Borradores;
using Nilogistic.Entity.Borradores;

namespace Nilogistic.DAL.Repositorios.Borradores;

/// <summary>
/// Persistencia de borradores automáticos (HU-071). El upsert protege unicidad con
/// <c>ux_borradores_usuario_formulario_entidad</c> y las limpiezas invocan las funciones
/// <c>SECURITY DEFINER</c> de <c>DB-1</c> para mantener a <c>nilogistic_app</c> sin <c>DELETE</c>.
/// </summary>
public sealed class RepositorioBorradores(NilogisticDbContext contexto) : IRepositorioBorradores
{
    public async Task<Borrador> GuardarAsync(Borrador borrador, CancellationToken cancelacion = default)
    {
        var filas = await contexto.Borradores
            .FromSqlInterpolated($"""
                insert into app.borradores
                    (usuario_id, clave_formulario, entidad_id, contenido, version_base, actualizado_utc, expira_utc)
                values
                    ({borrador.UsuarioId}, {borrador.ClaveFormulario}, {borrador.EntidadId}, {borrador.Contenido}::jsonb, {borrador.VersionBase}, {borrador.ActualizadoUtc}, {borrador.ExpiraUtc})
                on conflict (usuario_id, clave_formulario, entidad_id) do update
                set contenido = excluded.contenido,
                    version_base = excluded.version_base,
                    actualizado_utc = excluded.actualizado_utc,
                    expira_utc = excluded.expira_utc
                returning id, usuario_id, clave_formulario, entidad_id, contenido::text as contenido, version_base, actualizado_utc, expira_utc
                """)
            .AsNoTracking()
            .ToListAsync(cancelacion);

        return filas[0];
    }

    public Task<Borrador?> ObtenerAsync(
        Guid usuarioId,
        string claveFormulario,
        Guid? entidadId,
        CancellationToken cancelacion = default) =>
        entidadId.HasValue
            ? contexto.Borradores
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    b => b.UsuarioId == usuarioId
                        && b.ClaveFormulario == claveFormulario
                        && b.EntidadId == entidadId.Value,
                    cancelacion)
            : contexto.Borradores
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    b => b.UsuarioId == usuarioId
                        && b.ClaveFormulario == claveFormulario
                        && b.EntidadId == null,
                    cancelacion);

    public async Task<bool> DescartarAsync(
        Guid usuarioId,
        string claveFormulario,
        Guid? entidadId,
        CancellationToken cancelacion = default)
    {
        var afectadas = await contexto.Database
            .SqlQuery<int>($"select app.descartar_borrador({usuarioId}, {claveFormulario}, {entidadId}) as \"Value\"")
            .SingleAsync(cancelacion);

        return afectadas > 0;
    }

    public async Task<int> LimpiarExpiradosAsync(DateTime ahoraUtc, CancellationToken cancelacion = default) =>
        await contexto.Database
            .SqlQuery<int>($"select app.limpiar_borradores_expirados({ahoraUtc}) as \"Value\"")
            .SingleAsync(cancelacion);
}
