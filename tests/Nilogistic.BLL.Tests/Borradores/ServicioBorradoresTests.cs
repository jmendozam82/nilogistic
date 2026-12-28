using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Nilogistic.BLL.Borradores;
using Nilogistic.BLL.Servicios;
using Nilogistic.BLL.Tareas;
using Nilogistic.BLL.Tests.Infraestructura;
using Nilogistic.DAL.Interfaces.Borradores;
using Nilogistic.DTO.Borradores;
using Nilogistic.Entity.Borradores;
using Nilogistic.Entity.Comunes;
using Nilogistic.Pruebas.Base;
using Nilogistic.Utility.Borradores;

namespace Nilogistic.BLL.Tests.Borradores;

/// <summary>
/// Pruebas unitarias de guardado automático, conflicto, aislamiento, limpieza y límite de 1 MB
/// en <see cref="ServicioBorradores"/> y <see cref="TareaLimpiarBorradores"/> (HU-071 E1, E3..E6).
/// </summary>
public class ServicioBorradoresTests
{
    private static readonly DateTime Ahora = new(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid UsuarioA = Guid.Parse("aaaaaaaa-1111-1111-1111-aaaaaaaaaaaa");
    private static readonly Guid UsuarioB = Guid.Parse("bbbbbbbb-2222-2222-2222-bbbbbbbbbbbb");
    private static readonly Guid EntidadId = Guid.Parse("cccccccc-3333-3333-3333-cccccccccccc");

    private static (ServicioBorradores Servicio, Mock<IRepositorioBorradores> Repositorio) CrearServicio()
    {
        var repositorio = new Mock<IRepositorioBorradores>(MockBehavior.Strict);
        var reloj = new RelojDePrueba { AhoraUtc = Ahora };
        var servicio = new ServicioBorradores(repositorio.Object, new ValidadorGuardarBorrador(), reloj);
        return (servicio, repositorio);
    }

    [Fact]
    [Hu("HU-071", "E1")]
    public async Task GuardadoAutomaticoPersisteBorradorConVencimiento30DiasSinAuditoria()
    {
        typeof(Borrador).Should().NotBeAssignableTo<EntidadBase>(
            "el guardado de borradores no debe generar registros de auditoría (HU-071)");

        var (servicio, repositorio) = CrearServicio();
        Borrador? capturado = null;

        repositorio
            .Setup(r => r.GuardarAsync(It.IsAny<Borrador>(), It.IsAny<CancellationToken>()))
            .Callback<Borrador, CancellationToken>((b, _) => capturado = b)
            .ReturnsAsync((Borrador b, CancellationToken _) =>
            {
                b.Id = Guid.NewGuid();
                return b;
            });

        var resultado = await servicio.GuardarAsync(new GuardarBorradorRequest(
            UsuarioA,
            "  POST ",
            EntidadId,
            "{\"titulo\":\"Nuevo post logístico\",\"cuerpo\":\"Contenido largo\"}",
            "  v1  "));

        resultado.Estado.Should().Be(EstadoGuardadoBorrador.Guardado);
        resultado.BorradorId.Should().NotBeNull();
        resultado.ClaveFormulario.Should().Be(ClavesFormularioBorrador.Post);
        resultado.VersionBase.Should().Be("v1");
        resultado.ActualizadoUtc.Should().Be(Ahora);
        resultado.ExpiraUtc.Should().Be(Ahora.AddDays(30));
        resultado.Mensaje.Should().Be("Borrador guardado");

        capturado.Should().NotBeNull();
        capturado!.UsuarioId.Should().Be(UsuarioA);
        capturado.ClaveFormulario.Should().Be(ClavesFormularioBorrador.Post);
        capturado.EntidadId.Should().Be(EntidadId);
    }

    [Theory]
    [InlineData("", "{\"titulo\":\"a\"}")]
    [InlineData("otra-clave", "{\"titulo\":\"a\"}")]
    [InlineData("post", "no-es-json")]
    [InlineData("post", "[1,2,3]")]
    [Hu("HU-071", "E1")]
    public async Task ClaveNoPermitidaOContenidoInvalidoSeRechazaSinPersistir(string clave, string contenido)
    {
        var (servicio, repositorio) = CrearServicio();

        var resultado = await servicio.GuardarAsync(new GuardarBorradorRequest(
            UsuarioA, clave, null, contenido, null));

        resultado.Estado.Should().Be(EstadoGuardadoBorrador.Invalido);
        repositorio.Verify(r => r.GuardarAsync(It.IsAny<Borrador>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    [Hu("HU-071", "E3")]
    public async Task VersionActualDistintaMarcaConflictoAlRecuperar()
    {
        var (servicio, repositorio) = CrearServicio();
        repositorio
            .Setup(r => r.ObtenerAsync(UsuarioA, ClavesFormularioBorrador.Post, EntidadId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Borrador
            {
                Id = Guid.NewGuid(),
                UsuarioId = UsuarioA,
                ClaveFormulario = ClavesFormularioBorrador.Post,
                EntidadId = EntidadId,
                Contenido = "{\"titulo\":\"Editado\"}",
                VersionBase = "v1",
                ActualizadoUtc = Ahora.AddMinutes(-5),
                ExpiraUtc = Ahora.AddDays(30)
            });

        var conConflicto = await servicio.ObtenerAsync(UsuarioA, ClavesFormularioBorrador.Post, EntidadId, "v2");
        var sinConflicto = await servicio.ObtenerAsync(UsuarioA, ClavesFormularioBorrador.Post, EntidadId, "v1");

        conConflicto.Should().NotBeNull();
        conConflicto!.TieneConflicto.Should().BeTrue();
        conConflicto.VersionBase.Should().Be("v1");
        conConflicto.VersionActual.Should().Be("v2");

        sinConflicto.Should().NotBeNull();
        sinConflicto!.TieneConflicto.Should().BeFalse();
    }

    [Fact]
    [Hu("HU-071", "E4")]
    public async Task ObtenerYDescartarFiltradosEstrictamentePorUsuarioAutenticado()
    {
        var (servicio, repositorio) = CrearServicio();
        repositorio
            .Setup(r => r.ObtenerAsync(UsuarioB, ClavesFormularioBorrador.Newsletter, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Borrador?)null);
        repositorio
            .Setup(r => r.DescartarAsync(UsuarioB, ClavesFormularioBorrador.Newsletter, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var ajeno = await servicio.ObtenerAsync(UsuarioB, ClavesFormularioBorrador.Newsletter);
        var descartado = await servicio.DescartarAsync(UsuarioB, ClavesFormularioBorrador.Newsletter);
        var vacio = await servicio.ObtenerAsync(Guid.Empty, ClavesFormularioBorrador.Newsletter);

        ajeno.Should().BeNull();
        descartado.Should().BeFalse();
        vacio.Should().BeNull();
    }

    [Fact]
    [Hu("HU-071", "E5")]
    public async Task BorradorVencidoNoSeRecuperaYTareaLimpiarBorradoresEjecutaPurga()
    {
        var (servicio, repositorio) = CrearServicio();
        repositorio
            .Setup(r => r.ObtenerAsync(UsuarioA, ClavesFormularioBorrador.Evento, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Borrador
            {
                Id = Guid.NewGuid(),
                UsuarioId = UsuarioA,
                ClaveFormulario = ClavesFormularioBorrador.Evento,
                Contenido = "{\"titulo\":\"Caducado\"}",
                ActualizadoUtc = Ahora.AddDays(-31),
                ExpiraUtc = Ahora.AddDays(-1)
            });
        repositorio
            .Setup(r => r.LimpiarExpiradosAsync(Ahora, It.IsAny<CancellationToken>()))
            .ReturnsAsync(3);

        var expirado = await servicio.ObtenerAsync(UsuarioA, ClavesFormularioBorrador.Evento);
        var tarea = new TareaLimpiarBorradores(servicio, NullLogger<TareaLimpiarBorradores>.Instance);
        await tarea.EjecutarAsync(CancellationToken.None);

        expirado.Should().BeNull("un borrador vencido no debe recuperarse aunque la tarea diaria aún no haya corrido");
        tarea.Nombre.Should().Be("limpiar_borradores");
        repositorio.Verify(r => r.LimpiarExpiradosAsync(Ahora, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    [Hu("HU-071", "E6")]
    public async Task ContenidoMayorAUnMegabyteSeRechazaPidiendoGuardadoDefinitivo()
    {
        var (servicio, repositorio) = CrearServicio();
        const string prefijo = "{\"texto\":\"";
        const string sufijo = "\"}";
        var rellenoPermitido = new string('a', ConstantesBorradores.TamanoMaximoBytes - Encoding.UTF8.GetByteCount(prefijo) - Encoding.UTF8.GetByteCount(sufijo));
        var rellenoExcedido = rellenoPermitido + "b";

        repositorio
            .Setup(r => r.GuardarAsync(It.IsAny<Borrador>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Borrador b, CancellationToken _) =>
            {
                b.Id = Guid.NewGuid();
                return b;
            });

        var exacto = await servicio.GuardarAsync(new GuardarBorradorRequest(
            UsuarioA, ClavesFormularioBorrador.Post, null, prefijo + rellenoPermitido + sufijo, null));
        var excedido = await servicio.GuardarAsync(new GuardarBorradorRequest(
            UsuarioA, ClavesFormularioBorrador.Post, null, prefijo + rellenoExcedido + sufijo, null));

        exacto.Estado.Should().Be(EstadoGuardadoBorrador.Guardado);
        excedido.Estado.Should().Be(EstadoGuardadoBorrador.TamanoExcedido);
        excedido.Mensaje.Should().Be(ConstantesBorradores.MensajeTamanoExcedido);
        repositorio.Verify(r => r.GuardarAsync(It.IsAny<Borrador>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
