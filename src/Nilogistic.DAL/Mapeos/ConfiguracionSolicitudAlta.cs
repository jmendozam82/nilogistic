using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nilogistic.Entity.Catalogos;
using Nilogistic.Entity.Identidad;
using Nilogistic.Entity.Legal;
using Nilogistic.Entity.Solicitudes;

namespace Nilogistic.DAL.Mapeos;

/// <summary>
/// Mapeo de <see cref="SolicitudAlta"/> a <c>app.solicitudes_alta</c> (Fase 5 B §3.1, HU-025).
/// Hereda <c>EntidadBase</c>: las columnas base y el filtro de soft delete los aplica
/// <c>AplicarConvencionesEntidadBase</c>.
/// </summary>
public sealed class ConfiguracionSolicitudAlta : IEntityTypeConfiguration<SolicitudAlta>
{
    public void Configure(EntityTypeBuilder<SolicitudAlta> entidad)
    {
        entidad.ToTable("solicitudes_alta", "app");
        entidad.HasKey(solicitud => solicitud.Id).HasName("solicitudes_alta_pkey");

        entidad.Property(solicitud => solicitud.Tipo).HasColumnName("tipo").IsRequired();
        entidad.Property(solicitud => solicitud.Estado).HasColumnName("estado").IsRequired();
        entidad.Property(solicitud => solicitud.Nombres).HasColumnName("nombres");
        entidad.Property(solicitud => solicitud.Apellidos).HasColumnName("apellidos");
        entidad.Property(solicitud => solicitud.Correo).HasColumnName("correo").HasColumnType("citext").IsRequired();
        entidad.Property(solicitud => solicitud.Telefono).HasColumnName("telefono").IsRequired();
        entidad.Property(solicitud => solicitud.PaisId).HasColumnName("pais_id").HasColumnType("uuid");
        entidad.Property(solicitud => solicitud.DepartamentoId).HasColumnName("departamento_id").HasColumnType("uuid");
        entidad.Property(solicitud => solicitud.AreaLogisticaId).HasColumnName("area_logistica_id").HasColumnType("uuid").IsRequired();
        entidad.Property(solicitud => solicitud.AnosExperienciaRango).HasColumnName("anos_experiencia_rango");
        entidad.Property(solicitud => solicitud.LinkedinUrl).HasColumnName("linkedin_url");
        entidad.Property(solicitud => solicitud.Mensaje).HasColumnName("mensaje");
        entidad.Property(solicitud => solicitud.RazonSocial).HasColumnName("razon_social");
        entidad.Property(solicitud => solicitud.NombreComercial).HasColumnName("nombre_comercial");
        entidad.Property(solicitud => solicitud.Ruc).HasColumnName("ruc");
        entidad.Property(solicitud => solicitud.RucVerificado).HasColumnName("ruc_verificado").IsRequired();
        entidad.Property(solicitud => solicitud.ContactoNombre).HasColumnName("contacto_nombre");
        entidad.Property(solicitud => solicitud.ContactoCargo).HasColumnName("contacto_cargo");
        entidad.Property(solicitud => solicitud.SitioWeb).HasColumnName("sitio_web");
        entidad.Property(solicitud => solicitud.PlanInteres).HasColumnName("plan_interes");
        entidad.Property(solicitud => solicitud.TerminosId).HasColumnName("terminos_id").HasColumnType("uuid").IsRequired();
        entidad.Property(solicitud => solicitud.PrivacidadId).HasColumnName("privacidad_id").HasColumnType("uuid").IsRequired();
        entidad.Property(solicitud => solicitud.AceptadoUtc).HasColumnName("aceptado_utc").HasColumnType("timestamptz").IsRequired();
        entidad.Property(solicitud => solicitud.IpAceptacion).HasColumnName("ip_aceptacion").HasColumnType("inet").IsRequired();
        entidad.Property(solicitud => solicitud.RevisorId).HasColumnName("revisor_id").HasColumnType("uuid");
        entidad.Property(solicitud => solicitud.RevisadoUtc).HasColumnName("revisado_utc").HasColumnType("timestamptz");
        entidad.Property(solicitud => solicitud.MotivoRechazo).HasColumnName("motivo_rechazo");
        entidad.Property(solicitud => solicitud.NotaInterna).HasColumnName("nota_interna");
        entidad.Property(solicitud => solicitud.UsuarioCreadoId).HasColumnName("usuario_creado_id").HasColumnType("uuid");
        entidad.Property(solicitud => solicitud.OrganizacionCreadaId).HasColumnName("organizacion_creada_id").HasColumnType("uuid");

        entidad.HasOne<CatalogoValor>()
            .WithMany()
            .HasForeignKey(solicitud => solicitud.PaisId)
            .HasConstraintName("solicitudes_alta_pais_id_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        entidad.HasOne<CatalogoValor>()
            .WithMany()
            .HasForeignKey(solicitud => solicitud.DepartamentoId)
            .HasConstraintName("solicitudes_alta_departamento_id_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        entidad.HasOne<CatalogoValor>()
            .WithMany()
            .HasForeignKey(solicitud => solicitud.AreaLogisticaId)
            .HasConstraintName("solicitudes_alta_area_logistica_id_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        entidad.HasOne<DocumentoLegal>()
            .WithMany()
            .HasForeignKey(solicitud => solicitud.TerminosId)
            .HasConstraintName("solicitudes_alta_terminos_id_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        entidad.HasOne<DocumentoLegal>()
            .WithMany()
            .HasForeignKey(solicitud => solicitud.PrivacidadId)
            .HasConstraintName("solicitudes_alta_privacidad_id_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        entidad.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(solicitud => solicitud.RevisorId)
            .HasConstraintName("solicitudes_alta_revisor_id_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        entidad.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(solicitud => solicitud.UsuarioCreadoId)
            .HasConstraintName("solicitudes_alta_usuario_creado_id_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        entidad.HasIndex(solicitud => new { solicitud.Estado, solicitud.FechaCreacionUtc })
            .HasDatabaseName("ix_solicitudes_alta_estado_creado");

        entidad.HasIndex(solicitud => solicitud.Correo)
            .HasDatabaseName("ix_solicitudes_alta_correo");
    }
}
