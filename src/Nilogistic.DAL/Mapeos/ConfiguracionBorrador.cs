using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nilogistic.Entity.Borradores;
using Nilogistic.Entity.Identidad;

namespace Nilogistic.DAL.Mapeos;

/// <summary>
/// Mapeo de <see cref="Borrador"/> a <c>app.borradores</c> (Fase 5 B §4, HU-071).
/// No hereda <c>EntidadBase</c>: sin soft delete ni auditoría automática.
/// </summary>
public sealed class ConfiguracionBorrador : IEntityTypeConfiguration<Borrador>
{
    public void Configure(EntityTypeBuilder<Borrador> entidad)
    {
        entidad.ToTable("borradores", "app");
        entidad.HasKey(b => b.Id).HasName("borradores_pkey");

        entidad.Property(b => b.Id).HasColumnName("id").HasColumnType("uuid").HasDefaultValueSql("gen_random_uuid()");
        entidad.Property(b => b.UsuarioId).HasColumnName("usuario_id").HasColumnType("uuid").IsRequired();
        entidad.Property(b => b.ClaveFormulario).HasColumnName("clave_formulario").IsRequired();
        entidad.Property(b => b.EntidadId).HasColumnName("entidad_id").HasColumnType("uuid");
        entidad.Property(b => b.Contenido).HasColumnName("contenido").HasColumnType("jsonb").IsRequired();
        entidad.Property(b => b.VersionBase).HasColumnName("version_base");
        entidad.Property(b => b.ActualizadoUtc).HasColumnName("actualizado_utc").HasColumnType("timestamptz").IsRequired();
        entidad.Property(b => b.ExpiraUtc).HasColumnName("expira_utc").HasColumnType("timestamptz").IsRequired();

        entidad.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(b => b.UsuarioId)
            .HasConstraintName("borradores_usuario_id_fkey")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
