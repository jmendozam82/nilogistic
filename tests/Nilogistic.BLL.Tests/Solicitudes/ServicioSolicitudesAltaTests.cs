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
/// Pruebas unitarias de <see cref="ServicioSolicitudesAlta"/> (HU-025 E1..E6, FT-020).
/// </summary>
public class ServicioSolicitudesAltaTests
{
    private static readonly DateTime Ahora = new(2026, 12, 28, 15, 30, 0, DateTimeKind.Utc);
    private static readonly Guid AreaId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid DeptoId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid TerminosId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid PrivacidadId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private sealed class ContextoFalso(IPAddress? ip = null) : IContextoAuditoria
    {
        public Guid? UsuarioId => null;
        public string? Rol => null;
        public IPAddress? Ip => ip;
        public string? UserAgent => "Mozilla/5.0 (Nilogistic-Test)";
        public string? CorrelacionId => "corr-hu025";
    }

    private sealed class EscenarioMocks
    {
        public Mock<IRepositorioSolicitudesAlta> RepositorioSolicitudes { get; } = new();
        public Mock<IRepositorioCatalogos> RepositorioCatalogos { get; } = new();
        public Mock<IServicioDocumentosLegales> DocumentosLegales { get; } = new();
        public Mock<IServicioDestinatariosAviso> DestinatariosAviso { get; } = new();
        public Mock<IServicioPlantillasCorreo> Plantillas { get; } = new();
        public List<SolicitudAlta> Creadas { get; } = [];
        public List<AceptacionLegal> Aceptaciones { get; } = [];
        public List<RegistroAuditoria> Asientos { get; } = [];
        public List<SolicitudPlantilla> CorreosEncolados { get; } = [];

        public EscenarioMocks(bool incluirDestinatarioAdmin = true, int versionTerminos = 1, int versionPrivacidad = 1)
        {
            RepositorioCatalogos
                .Setup(r => r.ListarValoresActivosAsync(ClavesCatalogo.AreasLogisticas, It.IsAny<CancellationToken>()))
                .ReturnsAsync([new CatalogoValor { Id = AreaId, Nombre = "Transporte", Orden = 1, Provisional = true }]);

            RepositorioCatalogos
                .Setup(r => r.ListarValoresActivosAsync(ClavesCatalogo.Ubicaciones, It.IsAny<CancellationToken>()))
                .ReturnsAsync([new CatalogoValor { Id = DeptoId, Nombre = "Managua", Orden = 10, Provisional = true }]);

            RepositorioCatalogos
                .Setup(r => r.ExisteValorActivoAsync(ClavesCatalogo.AreasLogisticas, AreaId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(true);

            RepositorioCatalogos
                .Setup(r => r.ExisteValorActivoAsync(ClavesCatalogo.Ubicaciones, DeptoId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(true);

            RepositorioCatalogos
                .Setup(r => r.ListarPlanesActivosAsync("empresa", It.IsAny<CancellationToken>()))
                .ReturnsAsync([new Plan { Id = Guid.NewGuid(), TipoCliente = "empresa", Nombre = "Empresa Básica", Orden = 3, Provisional = true }]);

            DocumentosLegales
                .Setup(d => d.ObtenerVigenteAsync(TiposDocumentoLegal.Terminos, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new DocumentoLegalResponse(TerminosId, TiposDocumentoLegal.Terminos, versionTerminos, "<p>Términos</p>", Ahora.AddDays(-5), null, true));

            DocumentosLegales
                .Setup(d => d.ObtenerVigenteAsync(TiposDocumentoLegal.Privacidad, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new DocumentoLegalResponse(PrivacidadId, TiposDocumentoLegal.Privacidad, versionPrivacidad, "<p>Privacidad</p>", Ahora.AddDays(-5), null, true));

            DestinatariosAviso
                .Setup(d => d.ObtenerActivosAsync(ListasAviso.NuevasSolicitudes, It.IsAny<CancellationToken>()))
                .ReturnsAsync(incluirDestinatarioAdmin
                    ? [new DestinatarioAvisoResponse("admin@nilogistic.com", true)]
                    : []);

            Plantillas
                .Setup(p => p.EncolarAsync(It.IsAny<SolicitudPlantilla>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((SolicitudPlantilla s, CancellationToken _) =>
                {
                    CorreosEncolados.Add(s);
                    return new ResultadoEncolado(EstadoEncolado.Encolado, Guid.NewGuid(), null);
                });

            RepositorioSolicitudes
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
        }

        public ServicioSolicitudesAlta CrearServicio(IPAddress? ip = null) => new(
            RepositorioSolicitudes.Object,
            RepositorioCatalogos.Object,
            DocumentosLegales.Object,
            DestinatariosAviso.Object,
            Plantillas.Object,
            new ValidadorCrearSolicitudProfesional(),
            new ValidadorCrearSolicitudEmpresa(),
            new ContextoFalso(ip ?? IPAddress.Parse("198.51.100.42")),
            new RelojDePrueba { AhoraUtc = Ahora },
            Options.Create(new OpcionesCorreo { UrlBaseSitio = "https://staging.nilogistic.com" }),
            NullLogger<ServicioSolicitudesAlta>.Instance);
    }

    private static CrearSolicitudProfesionalRequest SolicitudValida(
        string correo = "maria.lopez@ejemplo.com",
        string? mensaje = "Experiencia en aduanas y transporte regional.",
        bool acepta = true,
        int vTerminos = 1,
        int vPrivacidad = 1) => new(
        "María José",
        "López Pérez",
        correo,
        "+505 8888 1234",
        DeptoId,
        null,
        AreaId,
        RangosExperienciaProfesional.CuatroASieteAnos,
        "https://www.linkedin.com/in/maria-lopez",
        mensaje,
        acepta,
        vTerminos,
        vPrivacidad);

    [Fact]
    [Hu("HU-025", "E1")]
    public async Task EnvioValidoCreaPendienteAuditaYEncolaCorreos()
    {
        var escenario = new EscenarioMocks(incluirDestinatarioAdmin: true);
        var servicio = escenario.CrearServicio();

        var resultado = await servicio.CrearSolicitudProfesionalAsync(SolicitudValida());

        resultado.Estado.Should().Be(EstadoRegistroSolicitud.Creada);
        resultado.SolicitudId.Should().NotBeNull();
        escenario.Creadas.Should().HaveCount(1);

        var creada = escenario.Creadas[0];
        creada.Tipo.Should().Be(TiposSolicitudAlta.Profesional);
        creada.Estado.Should().Be(EstadosSolicitudAlta.Pendiente);
        creada.TerminosId.Should().Be(TerminosId);
        creada.PrivacidadId.Should().Be(PrivacidadId);
        creada.AceptadoUtc.Should().Be(Ahora);
        creada.IpAceptacion.Should().Be(IPAddress.Parse("198.51.100.42"));

        escenario.Aceptaciones.Should().HaveCount(2);
        escenario.Aceptaciones.Should().OnlyContain(a =>
            a.Contexto == ContextosAceptacionLegal.SolicitudAlta &&
            a.ReferenciaId == creada.Id &&
            a.AceptadoUtc == Ahora);

        escenario.Asientos.Should().ContainSingle(a =>
            a.Accion == "solicitud_enviada" &&
            a.Entidad == "app.solicitudes_alta" &&
            a.EntidadId == creada.Id.ToString());

        escenario.CorreosEncolados.Should().HaveCount(2);
        escenario.CorreosEncolados.Should().Contain(c => c.Plantilla == "solicitud_recibida" && c.Destinatario == "maria.lopez@ejemplo.com");
        escenario.CorreosEncolados.Should().Contain(c => c.Plantilla == "nueva_solicitud" && c.Destinatario == "admin@nilogistic.com");
    }

    [Fact]
    [Hu("HU-025", "E1")]
    public async Task ListaDestinatariosVaciaToleraEnvioYEncolaAlSolicitante()
    {
        var escenario = new EscenarioMocks(incluirDestinatarioAdmin: false);
        var servicio = escenario.CrearServicio();

        var resultado = await servicio.CrearSolicitudProfesionalAsync(SolicitudValida());

        resultado.Estado.Should().Be(EstadoRegistroSolicitud.Creada);
        escenario.CorreosEncolados.Should().ContainSingle(c => c.Plantilla == "solicitud_recibida");
    }

    [Fact]
    [Hu("HU-025", "E2")]
    public async Task CamposInvalidosDevuelvenErroresPorCampoSinPersistir()
    {
        var escenario = new EscenarioMocks();
        var servicio = escenario.CrearServicio();

        var invalida = new CrearSolicitudProfesionalRequest(
            "",
            "",
            "correo-sin-arroba",
            "88881234",
            null,
            null,
            Guid.NewGuid(),
            "Otro",
            "http://no-es-linkedin.com/perfil",
            new string('a', 501),
            true,
            1,
            1);

        var resultado = await servicio.CrearSolicitudProfesionalAsync(invalida);

        resultado.Estado.Should().Be(EstadoRegistroSolicitud.ValidacionFallida);
        resultado.Errores.Select(e => e.Campo).Should().Contain(
        [
            nameof(CrearSolicitudProfesionalRequest.Nombres),
            nameof(CrearSolicitudProfesionalRequest.Apellidos),
            nameof(CrearSolicitudProfesionalRequest.Correo),
            nameof(CrearSolicitudProfesionalRequest.Telefono),
            nameof(CrearSolicitudProfesionalRequest.DepartamentoId),
            nameof(CrearSolicitudProfesionalRequest.AreaLogisticaId),
            nameof(CrearSolicitudProfesionalRequest.AnosExperienciaRango),
            nameof(CrearSolicitudProfesionalRequest.LinkedinUrl),
            nameof(CrearSolicitudProfesionalRequest.Mensaje)
        ]);
        escenario.Creadas.Should().BeEmpty();
        escenario.CorreosEncolados.Should().BeEmpty();
    }

    [Fact]
    [Hu("HU-025", "E3")]
    public async Task SinConsentimientoRechazaSinPersistir()
    {
        var escenario = new EscenarioMocks();
        var servicio = escenario.CrearServicio();

        var resultado = await servicio.CrearSolicitudProfesionalAsync(SolicitudValida(acepta: false));

        resultado.Estado.Should().Be(EstadoRegistroSolicitud.ConsentimientoRequerido);
        resultado.Errores.Should().ContainSingle(e => e.Campo == nameof(CrearSolicitudProfesionalRequest.AceptaTerminosYPrivacidad));
        escenario.Creadas.Should().BeEmpty();
        escenario.CorreosEncolados.Should().BeEmpty();
    }

    [Fact]
    [Hu("HU-025", "E3")]
    public async Task VersionLegalObsoletaRechazaYDevuelveVersionesVigentes()
    {
        var escenario = new EscenarioMocks(versionTerminos: 2, versionPrivacidad: 3);
        var servicio = escenario.CrearServicio();

        var resultado = await servicio.CrearSolicitudProfesionalAsync(SolicitudValida(vTerminos: 1, vPrivacidad: 1));

        resultado.Estado.Should().Be(EstadoRegistroSolicitud.VersionLegalObsoleta);
        resultado.TerminosVersionVigente.Should().Be(2);
        resultado.PrivacidadVersionVigente.Should().Be(3);
        escenario.Creadas.Should().BeEmpty();
    }

    [Fact]
    [Hu("HU-025", "E5")]
    public async Task MensajeConHtmlSeGuardaComoTextoControladoSinEjecucion()
    {
        var escenario = new EscenarioMocks();
        var servicio = escenario.CrearServicio();
        const string payload = "<script>alert('xss')</script> Hola <b>mundo</b>";

        var resultado = await servicio.CrearSolicitudProfesionalAsync(SolicitudValida(mensaje: payload));

        resultado.Estado.Should().Be(EstadoRegistroSolicitud.Creada);
        escenario.Creadas.Should().ContainSingle();
        escenario.Creadas[0].Mensaje.Should().Be(payload);
    }

    [Fact]
    [Hu("HU-025", "E6")]
    public async Task CorreoRepetidoEnR1CreaSegundaSolicitudPendiente()
    {
        var escenario = new EscenarioMocks();
        var servicio = escenario.CrearServicio();

        var primero = await servicio.CrearSolicitudProfesionalAsync(SolicitudValida("repetido@nilogistic.com"));
        var segundo = await servicio.CrearSolicitudProfesionalAsync(SolicitudValida("repetido@nilogistic.com"));

        primero.Estado.Should().Be(EstadoRegistroSolicitud.Creada);
        segundo.Estado.Should().Be(EstadoRegistroSolicitud.Creada);
        segundo.SolicitudId.Should().NotBeNull();
        segundo.SolicitudId!.Value.Should().NotBe(primero.SolicitudId!.Value);
        escenario.Creadas.Should().HaveCount(2);
    }
}
