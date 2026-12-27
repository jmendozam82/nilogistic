using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nilogistic.Entity.Identidad;

namespace Nilogistic.DAL.Mapeos;

public sealed class ConfiguracionLimiteIp : IEntityTypeConfiguration<LimiteIp>
{
    public void Configure(EntityTypeBuilder<LimiteIp> entidad)
    {
        entidad.ToTable("limite_ip", "identidad");
        entidad.HasKey(origen => origen.IpGrupo).HasName("limite_ip_pkey");
        entidad.Property(origen => origen.IpGrupo).HasColumnName("ip_grupo").HasColumnType("cidr").IsRequired();
        entidad.Property(origen => origen.VentanaInicioUtc).HasColumnName("ventana_inicio_utc").HasColumnType("timestamptz").IsRequired();
        entidad.Property(origen => origen.Fallidos).HasColumnName("fallidos").IsRequired();
        entidad.Property(origen => origen.DesafioRequerido).HasColumnName("desafio_requerido").IsRequired();
        entidad.Property(origen => origen.BloqueoHastaUtc).HasColumnName("bloqueo_hasta_utc").HasColumnType("timestamptz");
    }
}
