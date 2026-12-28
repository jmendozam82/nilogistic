using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Nilogistic.BLL.Interfaces;
using Nilogistic.BLL.Servicios;
using Nilogistic.BLL.Solicitudes;
using Nilogistic.BLL.Tests.Infraestructura;
using Nilogistic.DAL.Interfaces.Catalogos;
using Nilogistic.DAL.Interfaces.Solicitudes;
using Nilogistic.DTO.Avisos;
using Nilogistic.DTO.Correos;
using Nilogistic.DTO.Legal;
using Nilogistic.DTO.Solicitudes;
using Nilogistic.Entity.Auditoria;
using Nilogistic.Entity.Catalogos;
using Nilogistic.Entity.Legal;
using Nilogistic.Entity.Planes;
using Nilogistic.Entity.Solicitudes;
using Nilogistic.Pruebas.Base;
using Nilogistic.Utility.Avisos;
using Nilogistic.Utility.Catalogos;
using Nilogistic.Utility.Configuracion;
using Nilogistic.Utility.Contratos;
using Nilogistic.Utility.Legal;

namespace Nilogistic.BLL.Tests.Solicitudes;

/// <summary>
/// Pruebas unitarias de alta de Cliente-Empresa en <see cref="ServicioSolicitudesAlta"/> (HU-026 E1..E5).
/// </summary>
public class ServicioSolicitudesAltaEmpresaTests
{
    private static readonly DateTime Ahora = new(2026, 12, 28, 17, 0, 0, DateTimeKind.Utc);
    private static readonly Guid AreaId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid DeptoId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid TerminosId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid PrivacidadId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private sealed class ContextoFalso : IContextoAuditoria
    {
        public Guid? UsuarioId => null;
        public string? Rol => null;
        public IPAddress? Ip => IPAddress.Parse("198.51.100.55");
        public string? UserAgent => "Mozilla/5.0 (Nilogistic-Test)";
        public string? CorrelacionId => "corr-hu026";
    }

    private sealed class EscenarioEmpresa
    {
        public List<SolicitudAlta> Creadas { get; } = [];
        public List<AceptacionLegal> Aceptaciones { get; } = [];
        public List<RegistroAuditoria> Asientos { get; } = [];
        public List<SolicitudPlantilla> Correos { get; } = [];

        public ServicioSolicitudesAlta CrearServicio()
        {
            var repoSolicitudes = new Mock<IRepositorioSolicitudesAlta>();
            var repoCatalogos = new Mock<IRepositorioCatalogos>();
            var docLegales = new Mock<IServicioDocumentosLegales>();
            var destinatarios = new Mock<IServicioDestinatariosAviso>();
            var plantillas = new Mock<IServicioPlantillasCorreo>();

            repoCatalogos
                .Setup(r => r.ListarValoresActivosAsync(ClavesCatalogo.AreasLogisticas, It.IsAny<CancellationToken>()))
                .ReturnsAsync([new CatalogoValor { Id = AreaId, Nombre = "Transporte", Orden = 1, Provisional = true }]);
            repoCatalogos
                .Setup(r => r.ListarValoresActivosAsync(ClavesCatalogo.Ubicaciones, It.IsAny<CancellationToken>()))
                .ReturnsAsync([new CatalogoValor { Id = DeptoId, Nombre = "Managua", Orden = 10, Provisional = true }]);
            repoCatalogos
                .Setup(r => r.ExisteValorActivoAsync(ClavesCatalogo.AreasLogisticas, AreaId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(true);
            repoCatalogos
                .Setup(r => r.ExisteValorActivoAsync(ClavesCatalogo.Ubicaciones, DeptoId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(true);
            repoCatalogos
                .Setup(r => r.ListarPlanesActivosAsync("empresa", It.IsAny<CancellationToken>()))
                .ReturnsAsync(
                [
                    new Plan { Id = Guid.NewGuid(), TipoCliente = "empresa", Nombre = "Empresa Básica", Orden = 3, Provisional = true },
                    new Plan { Id = Guid.NewGuid(), TipoCliente = "empresa", Nombre = "Empresa Plus", Orden = 4, Provisional = true }
                ]);

            docLegales
                .Setup(d => d.ObtenerVigenteAsync(TiposDocumentoLegal.Terminos, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new DocumentoLegalResponse(TerminosId, TiposDocumentoLegal.Terminos, 1, "<p>Términos</p>", Ahora.AddDays(-1), null, true));
            docLegales
                .Setup(d => d.ObtenerVigenteAsync(TiposDocumentoLegal.Privacidad, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new DocumentoLegalResponse(PrivacidadId, TiposDocumentoLegal.Privacidad, 1, "<p>Privacidad</p>", Ahora.AddDays(-1), null, true));

            destinatarios
                .Setup(d => d.ObtenerActivosAsync(ListasAviso.NuevasSolicitudes, It.IsAny<CancellationToken>()))
                .ReturnsAsync([new DestinatarioAvisoResponse("admin@nilogistic.com", true)]);

            plantillas
                .Setup(p => p.EncolarAsync(It.IsAny<SolicitudPlantilla>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((SolicitudPlantilla s, CancellationToken _) =>
                {
                    Correos.Add(s);
                    return new ResultadoEncolado(EstadoEncolado.Encolado, Guid.NewGuid(), null);
                });

            repoSolicitudes
                .Setup(r => r.CrearAsync(
                    It.IsAny<SolicitudAlta>(),
                    It.IsAny<IReadOnlyList<AceptacionLegal>>(),
                    It.IsAny<RegistroAuditoria>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync((SolicitudAlta s, IReadOnlyList<AceptacionLegal> a, RegistroAuditoria r, CancellationToken _) =>
                {
                    Creadas.Add(s);
                    Aceptaciones.AddRange(a);
                    Asientos.Add(r);
                    return s;
                });

            return new ServicioSolicitudesAlta(
                repoSolicitudes.Object,
                repoCatalogos.Object,
                docLegales.Object,
                destinatarios.Object,
                plantillas.Object,
                new ValidadorCrearSolicitudProfesional(),
                new ValidadorCrearSolicitudEmpresa(),
                new ContextoFalso(),
                new RelojDePrueba { AhoraUtc = Ahora },
                Options.Create(new OpcionesCorreo { UrlBaseSitio = "https://staging.nilogistic.com" }),
                NullLogger<ServicioSolicitudesAlta>.Instance);
        }
    }

    private static CrearSolicitudEmpresaRequest SolicitudValida(
        string ruc = "j0310000000001",
        string? sitioWeb = "https://www.transportespacifico.ni",
        string? planInteres = "Empresa Plus") => new(
        "Transportes del Pacífico S.A.",
        "TransPacífico",
        ruc,
        AreaId,
        DeptoId,
        sitioWeb,
        planInteres,
        "Roberto Gómez",
        "Gerente de Operaciones",
        "rgomez@transpacifico.ni",
        "+505 2222 3333",
        "Interesados en publicar vacantes regionales.",
        true,
        1,
        1);

    [Fact]
    [Hu("HU-026", "E1")]
    public async Task EnvioValidoEmpresaCreaPendienteAuditaYEncolaCorreos()
    {
        var escenario = new EscenarioEmpresa();
        var servicio = escenario.CrearServicio();

        var resultado = await servicio.CrearSolicitudEmpresaAsync(SolicitudValida());

        resultado.Estado.Should().Be(EstadoRegistroSolicitud.Creada);
        escenario.Creadas.Should().ContainSingle();

        var creada = escenario.Creadas[0];
        creada.Tipo.Should().Be(TiposSolicitudAlta.Empresa);
        creada.Estado.Should().Be(EstadosSolicitudAlta.Pendiente);
        creada.RazonSocial.Should().Be("Transportes del Pacífico S.A.");
        creada.NombreComercial.Should().Be("TransPacífico");
        creada.ContactoNombre.Should().Be("Roberto Gómez");
        creada.ContactoCargo.Should().Be("Gerente de Operaciones");
        creada.PlanInteres.Should().Be("Empresa Plus");

        escenario.Aceptaciones.Should().HaveCount(2);
        escenario.Asientos.Should().ContainSingle(a => a.Accion == "solicitud_enviada");
        escenario.Correos.Should().Contain(c => c.Plantilla == "solicitud_recibida" && c.Variables["nombre"] == "Roberto Gómez");
        escenario.Correos.Should().Contain(c => c.Plantilla == "nueva_solicitud" && c.Variables["empresa"].Contains("TransPacífico"));
    }

    [Theory]
    [Hu("HU-026", "E2")]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("J031@00001")]
    [InlineData("------")]
    [InlineData("RUC CON ESPACIOS")]
    public async Task RucInvalidoDevuelveErrorEnCampoRucSinPersistir(string rucInvalido)
    {
        var escenario = new EscenarioEmpresa();
        var servicio = escenario.CrearServicio();

        var resultado = await servicio.CrearSolicitudEmpresaAsync(SolicitudValida(ruc: rucInvalido));

        resultado.Estado.Should().Be(EstadoRegistroSolicitud.ValidacionFallida);
        resultado.Errores.Should().Contain(e => e.Campo == nameof(CrearSolicitudEmpresaRequest.Ruc));
        escenario.Creadas.Should().BeEmpty();
        escenario.Correos.Should().BeEmpty();
    }

    [Theory]
    [Hu("HU-026", "E3")]
    [InlineData("transpacifico.ni")]
    [InlineData("ftp://transpacifico.ni")]
    [InlineData("https://localhost")]
    public async Task SitioWebMalFormadoDevuelveErrorEnSitioWeb(string urlInvalida)
    {
        var escenario = new EscenarioEmpresa();
        var servicio = escenario.CrearServicio();

        var resultado = await servicio.CrearSolicitudEmpresaAsync(SolicitudValida(sitioWeb: urlInvalida));

        resultado.Estado.Should().Be(EstadoRegistroSolicitud.ValidacionFallida);
        resultado.Errores.Should().Contain(e => e.Campo == nameof(CrearSolicitudEmpresaRequest.SitioWeb));
        escenario.Creadas.Should().BeEmpty();
    }

    [Fact]
    [Hu("HU-026", "E4")]
    public async Task SolicitudEmpresaSinPlanDeInteresSeAcepta()
    {
        var escenario = new EscenarioEmpresa();
        var servicio = escenario.CrearServicio();

        var resultado = await servicio.CrearSolicitudEmpresaAsync(SolicitudValida(planInteres: null));

        resultado.Estado.Should().Be(EstadoRegistroSolicitud.Creada);
        escenario.Creadas.Should().ContainSingle();
        escenario.Creadas[0].PlanInteres.Should().BeNull();
    }

    [Fact]
    [Hu("HU-026", "E4")]
    public async Task PlanDeInteresInexistenteSeRechaza()
    {
        var escenario = new EscenarioEmpresa();
        var servicio = escenario.CrearServicio();

        var resultado = await servicio.CrearSolicitudEmpresaAsync(SolicitudValida(planInteres: "Plan Inventado"));

        resultado.Estado.Should().Be(EstadoRegistroSolicitud.ValidacionFallida);
        resultado.Errores.Should().Contain(e => e.Campo == nameof(CrearSolicitudEmpresaRequest.PlanInteres));
        escenario.Creadas.Should().BeEmpty();
    }

    [Fact]
    [Hu("HU-026", "E5")]
    public async Task RucValidoSeGuardaSiempreSinVerificarYNormalizado()
    {
        var escenario = new EscenarioEmpresa();
        var servicio = escenario.CrearServicio();

        var resultado = await servicio.CrearSolicitudEmpresaAsync(SolicitudValida(ruc: "j031-0000-0001a"));

        resultado.Estado.Should().Be(EstadoRegistroSolicitud.Creada);
        escenario.Creadas[0].Ruc.Should().Be("J031-0000-0001A");
        escenario.Creadas[0].RucVerificado.Should().BeFalse();
    }
}
