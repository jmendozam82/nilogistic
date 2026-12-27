using System.Net;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Nilogistic.DAL.Contexto;
using Nilogistic.Entity.Identidad;

namespace Nilogistic.DAL.Tests.Identidad;

public class ModeloLimiteIpTests
{
    [Fact]
    public void El_modelo_de_ef_core_mapea_limite_ip_a_cidr_sin_errores()
    {
        var opciones = new DbContextOptionsBuilder<NilogisticDbContext>()
            .UseNpgsql("Host=127.0.0.1;Database=nilogistic")
            .Options;

        using var contexto = new NilogisticDbContext(opciones);
        var entidad = contexto.Model.FindEntityType(typeof(LimiteIp));

        entidad.Should().NotBeNull();
        var propiedad = entidad!.FindProperty(nameof(LimiteIp.IpGrupo));
        propiedad.Should().NotBeNull();
        propiedad!.GetColumnType().Should().Be("cidr");
        propiedad.GetValueConverter()!.ProviderClrType.Should().Be(typeof(IPNetwork));
    }
}
