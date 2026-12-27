using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Nilogistic.BLL.Interfaces;
using Nilogistic.BLL.Parametros;
using Nilogistic.BLL.Servicios;
using Nilogistic.DAL.Interfaces;
using Nilogistic.DAL.Interfaces.Identidad;
using Nilogistic.DTO.Correos;
using Nilogistic.DTO.Identidad;
using Nilogistic.Entity.Auditoria;
using Nilogistic.Entity.Identidad;
using Nilogistic.Utility.Configuracion;
using Nilogistic.Utility.Contratos;
using Nilogistic.Utility.Seguridad;

namespace Nilogistic.BLL.Tests.Identidad;

public class ServicioBloqueoAccesoTests
{
    private static readonly DateTime Ahora = new(2026, 11, 25, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid IdUsuario = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private const string Correo = "cliente@prueba.nilogistic.com";
    private const string IpTexto = "203.0.113.42";
    private const string GrupoIp = "203.0.113.42/32";

    private sealed class ContextoFalso(IPAddress? ip) : IContextoAuditoria
    {
        public Guid? UsuarioId => null;
        public string? Rol => null;
        public IPAddress? Ip => ip;
        public string? UserAgent => "prueba-hu018/1.0";
        public string? CorrelacionId => "corr-hu018";
    }

    private sealed class RegistroDePruebas
    {
        public RegistroDePruebas(
            IPAddress? ip = null,
            int intentosCuenta = 5,
            int desafioIp = 10,
            int bloqueoIp = 20,
            int minutosCuenta = 15,
            int minutosIp = 15,
            int minutosVentana = 15)
        {
            Ip = ip ?? IPAddress.Parse(IpTexto);
            Parametros = new Mock<IServicioParametros>();
            Parametros
                .Setup(p => p.ObtenerEnteroAsync(ClavesParametro.BloqueoCuentaIntentos, It.IsAny<CancellationToken>()))
                .ReturnsAsync(intentosCuenta);
            Parametros
                .Setup(p => p.ObtenerEnteroAsync(ClavesParametro.BloqueoIpDesafioIntentos, It.IsAny<CancellationToken>()))
                .ReturnsAsync(desafioIp);
            Parametros
                .Setup(p => p.ObtenerEnteroAsync(ClavesParametro.BloqueoIpIntentos, It.IsAny<CancellationToken>()))
                .ReturnsAsync(bloqueoIp);
            Parametros
                .Setup(p => p.ObtenerDuracionAsync(ClavesParametro.BloqueoCuentaVentanaMin, It.IsAny<CancellationToken>()))
                .ReturnsAsync(TimeSpan.FromMinutes(minutosVentana));
            Parametros
                .Setup(p => p.ObtenerDuracionAsync(ClavesParametro.BloqueoCuentaDuracionMin, It.IsAny<CancellationToken>()))
                .ReturnsAsync(TimeSpan.FromMinutes(minutosCuenta));
            Parametros
                .Setup(p => p.ObtenerDuracionAsync(ClavesParametro.BloqueoIpDuracionMin, It.IsAny<CancellationToken>()))
                .ReturnsAsync(TimeSpan.FromMinutes(minutosIp));

            LimiteIp = new Mock<IRepositorioLimiteIp>();
            LimiteIp
                .Setup(r => r.RegistrarFalloAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((string grupo, DateTime ahora, TimeSpan _, CancellationToken _) =>
                    new LimiteIp { IpGrupo = grupo, VentanaInicioUtc = ahora, Fallidos = 1 });
            LimiteIp
                .Setup(r => r.AplicarEstadoAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<bool>(), It.IsAny<DateTime?>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(true);

            Usuarios = new Mock<IRepositorioUsuarios>();
            Usuarios
                .Setup(r => r.IncrementarIntentoFallidoAsync(It.IsAny<Guid>(), It.IsAny<DateTime>(), It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((Guid _, DateTime _, TimeSpan _, CancellationToken _) =>
                    new Usuario { Id = IdUsuario, Correo = Correo, IntentosFallidos = 1, IntentosVentanaInicioUtc = Ahora });
            Usuarios
                .Setup(r => r.FijarBloqueoAsync(It.IsAny<Guid>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<RegistroAuditoria>(), It.IsAny<CancellationToken>()))
                .Callback<Guid, DateTime, DateTime, RegistroAuditoria, CancellationToken>((_, _, _, asiento, _) => Asientos.Add(asiento))
                .ReturnsAsync(true);
            Usuarios
                .Setup(r => r.DesbloquearAsync(It.IsAny<Guid>(), It.IsAny<DateTime>(), It.IsAny<RegistroAuditoria>(), It.IsAny<CancellationToken>()))
                .Callback<Guid, DateTime, RegistroAuditoria, CancellationToken>((_, _, asiento, _) => Asientos.Add(asiento))
                .ReturnsAsync(true);

            Plantillas = new Mock<IServicioPlantillasCorreo>();
            Plantillas
                .Setup(p => p.EncolarAsync(It.IsAny<SolicitudPlantilla>(), It.IsAny<CancellationToken>()))
                .Callback<SolicitudPlantilla, CancellationToken>((s, _) => Solicitudes.Add(s))
                .ReturnsAsync(new ResultadoEncolado(EstadoEncolado.Encolado, Guid.NewGuid(), null));

            Servicio = new ServicioBloqueoAcceso(
                LimiteIp.Object,
                Usuarios.Object,
                Parametros.Object,
                Plantillas.Object,
                new ContextoFalso(Ip),
                new RelojFalso(),
                Options.Create(new OpcionesCorreo { UrlBaseSitio = "https://nilogistic.com/" }),
                NullLogger<ServicioBloqueoAcceso>.Instance);
        }

        public IPAddress Ip { get; }

        public Mock<IServicioParametros> Parametros { get; }

        public Mock<IRepositorioLimiteIp> LimiteIp { get; }

        public Mock<IRepositorioUsuarios> Usuarios { get; }

        public Mock<IServicioPlantillasCorreo> Plantillas { get; }

        public List<RegistroAuditoria> Asientos { get; } = [];

        public List<SolicitudPlantilla> Solicitudes { get; } = [];

        public ServicioBloqueoAcceso Servicio { get; }
    }

    private sealed class RelojFalso : IRelojUtc
    {
        public DateTime AhoraUtc { get; set; } = Ahora;
    }

    private static DatosIntentoAccesoDto UsuarioValido(int? fallidos = null) => new(
        IdUsuario,
        Correo,
        NombresRol.Profesional,
        true,
        Ahora.AddDays(-1),
        true,
        null);

    [Fact]
    [Hu("HU-018", "E1")]
    public async Task En_quince_minutos_cinco_fallos_bloquean_la_cuenta_auditan_y_avisan()
    {
        var registro = new RegistroDePruebas();
        registro.Usuarios
            .Setup(r => r.IncrementarIntentoFallidoAsync(IdUsuario, Ahora, TimeSpan.FromMinutes(15), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Usuario
            {
                Id = IdUsuario,
                Correo = Correo,
                IntentosFallidos = 5,
                IntentosVentanaInicioUtc = Ahora.AddMinutes(-14)
            });

        var estado = await registro.Servicio.RegistrarFalloAsync(UsuarioValido());

        estado.Estado.Should().Be(EstadoOrigen.Normal);
        registro.Usuarios.Verify(
            r => r.FijarBloqueoAsync(
                IdUsuario,
                Ahora,
                Ahora.AddMinutes(15),
                It.IsAny<RegistroAuditoria>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
        registro.Solicitudes.Should().ContainSingle();
        registro.Solicitudes[0].Plantilla.Should().Be("cuenta_bloqueada");
        registro.Solicitudes[0].ClaveIdempotencia.Should().Be(
            $"cuenta_bloqueada:{IdUsuario:N}:{Ahora.AddMinutes(15):yyyyMMddHHmmss}");
        registro.Solicitudes[0].Variables["minutos_bloqueo"].Should().Be("15");
        registro.Solicitudes[0].Variables["nombre"].Should().Be("cliente");
        registro.Asientos.Should().ContainSingle(a => a.Accion == "cuenta_bloqueada");
        var asiento = registro.Asientos[0];
        asiento.Ip.Should().Be(IPAddress.Parse(IpTexto));
        asiento.Despues.Should().Contain("bloqueo_fin_utc");
        asiento.Detalle.Should().NotContainAny("contrasena", "password", "token", "user_agent");
        asiento.Detalle.Should().Contain(GrupoIp);
    }

    [Fact]
    [Hu("HU-018", "E1")]
    public async Task La_ventana_vencida_reinicia_el_contador_y_no_bloquea()
    {
        var registro = new RegistroDePruebas();
        registro.Usuarios
            .Setup(r => r.IncrementarIntentoFallidoAsync(IdUsuario, Ahora, TimeSpan.FromMinutes(15), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Usuario
            {
                Id = IdUsuario,
                Correo = Correo,
                IntentosFallidos = 1,
                IntentosVentanaInicioUtc = Ahora
            });

        await registro.Servicio.RegistrarFalloAsync(UsuarioValido());

        registro.Usuarios.Verify(r => r.FijarBloqueoAsync(
            It.IsAny<Guid>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(),
            It.IsAny<RegistroAuditoria>(), It.IsAny<CancellationToken>()), Times.Never);
        registro.Solicitudes.Should().BeEmpty();
    }

    [Fact]
    [Hu("HU-018", "E1")]
    public async Task El_intento_de_cuenta_se_topea_con_la_cota_no_relajable()
    {
        var registro = new RegistroDePruebas(intentosCuenta: 999);
        registro.Usuarios
            .Setup(r => r.IncrementarIntentoFallidoAsync(IdUsuario, Ahora, TimeSpan.FromMinutes(15), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Usuario
            {
                Id = IdUsuario,
                Correo = Correo,
                IntentosFallidos = 10,
                IntentosVentanaInicioUtc = Ahora
            });

        await registro.Servicio.RegistrarFalloAsync(UsuarioValido());

        registro.Usuarios.Verify(r => r.FijarBloqueoAsync(
            IdUsuario, Ahora, Ahora.AddMinutes(15),
            It.IsAny<RegistroAuditoria>(), It.IsAny<CancellationToken>()), Times.Once,
            "LimitesNoRelajables fija el máximo de 5 intentos en 10");
    }

    [Fact]
    [Hu("HU-018", "E1")]
    public async Task Relaciones_de_parametros_inconsistentes_fallan_cerrado()
    {
        var registro = new RegistroDePruebas(desafioIp: 20, bloqueoIp: 20);

        var accion = async () => await registro.Servicio.RegistrarFalloAsync(UsuarioValido());

        await accion.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage(ReglasRelacionales.MensajeDesafio);
        registro.LimiteIp.Verify(
            r => r.RegistrarFalloAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    [Hu("HU-018", "E3")]
    public async Task A_diez_fallos_la_ip_exige_desafio_y_a_veinte_se_bloquea()
    {
        var desafio = new RegistroDePruebas();
        desafio.LimiteIp
            .Setup(r => r.RegistrarFalloAsync(GrupoIp, Ahora, TimeSpan.FromMinutes(15), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LimiteIp
            {
                IpGrupo = GrupoIp,
                VentanaInicioUtc = Ahora.AddMinutes(-5),
                Fallidos = 10,
                DesafioRequerido = false
            });

        var estadoDesafio = await desafio.Servicio.RegistrarFalloAsync(null);

        estadoDesafio.Estado.Should().Be(EstadoOrigen.RequiereDesafio);
        desafio.LimiteIp.Verify(
            r => r.AplicarEstadoAsync(GrupoIp, Ahora, true, null, false, It.IsAny<CancellationToken>()),
            Times.Once);

        var bloqueo = new RegistroDePruebas();
        bloqueo.LimiteIp
            .Setup(r => r.RegistrarFalloAsync(GrupoIp, Ahora, TimeSpan.FromMinutes(15), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LimiteIp
            {
                IpGrupo = GrupoIp,
                VentanaInicioUtc = Ahora.AddMinutes(-5),
                Fallidos = 20,
                DesafioRequerido = true
            });

        var estadoBloqueo = await bloqueo.Servicio.RegistrarFalloAsync(null);

        estadoBloqueo.Estado.Should().Be(EstadoOrigen.Bloqueado);
        bloqueo.LimiteIp.Verify(
            r => r.AplicarEstadoAsync(GrupoIp, Ahora, true, Ahora.AddMinutes(15), true, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    [Hu("HU-018", "E3")]
    public async Task Un_bloqueo_de_ip_vigente_no_se_extiende_con_nuevos_fallos()
    {
        var registro = new RegistroDePruebas();
        registro.LimiteIp
            .Setup(r => r.RegistrarFalloAsync(GrupoIp, Ahora, TimeSpan.FromMinutes(15), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LimiteIp
            {
                IpGrupo = GrupoIp,
                VentanaInicioUtc = Ahora,
                Fallidos = 25,
                DesafioRequerido = true,
                BloqueoHastaUtc = Ahora.AddMinutes(5)
            });

        var estado = await registro.Servicio.RegistrarFalloAsync(null);

        estado.Estado.Should().Be(EstadoOrigen.Bloqueado);
        registro.LimiteIp.Verify(
            r => r.AplicarEstadoAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<bool>(), It.IsAny<DateTime?>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    [Hu("HU-018", "E4")]
    public async Task Cuenta_inactiva_sin_activar_o_sin_bloqueo_no_suma_fallos_pero_la_ip_si()
    {
        foreach (var datos in new[]
        {
            UsuarioValido() with { Activo = false },
            UsuarioValido() with { CuentaActivadaUtc = null },
            UsuarioValido() with { BloqueoHabilitado = false },
            UsuarioValido() with { BloqueoFinUtc = Ahora.AddMinutes(10) },
            (DatosIntentoAccesoDto?)null
        })
        {
            var registro = new RegistroDePruebas();

            await registro.Servicio.RegistrarFalloAsync(datos);

            registro.LimiteIp.Verify(
                r => r.RegistrarFalloAsync(GrupoIp, Ahora, TimeSpan.FromMinutes(15), It.IsAny<CancellationToken>()),
                Times.Once);
            registro.Usuarios.Verify(
                r => r.IncrementarIntentoFallidoAsync(It.IsAny<Guid>(), It.IsAny<DateTime>(), It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }
    }

    [Fact]
    [Hu("HU-018", "E3")]
    public async Task Consultar_origen_clasifica_normal_desafio_y_bloqueo()
    {
        var registro = new RegistroDePruebas();
        (await registro.Servicio.ConsultarOrigenAsync(IPAddress.Parse(IpTexto))).Estado
            .Should().Be(EstadoOrigen.Normal);

        registro.LimiteIp
            .Setup(r => r.ConsultarAsync(GrupoIp, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LimiteIp
            {
                IpGrupo = GrupoIp,
                VentanaInicioUtc = Ahora.AddMinutes(-5),
                Fallidos = 12,
                DesafioRequerido = true
            });
        (await registro.Servicio.ConsultarOrigenAsync(IPAddress.Parse(IpTexto))).Estado
            .Should().Be(EstadoOrigen.RequiereDesafio);

        registro.LimiteIp
            .Setup(r => r.ConsultarAsync(GrupoIp, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LimiteIp
            {
                IpGrupo = GrupoIp,
                VentanaInicioUtc = Ahora.AddMinutes(-5),
                Fallidos = 21,
                DesafioRequerido = true,
                BloqueoHastaUtc = Ahora.AddMinutes(10)
            });
        (await registro.Servicio.ConsultarOrigenAsync(IPAddress.Parse(IpTexto))).Estado
            .Should().Be(EstadoOrigen.Bloqueado);

        registro.LimiteIp
            .Setup(r => r.ConsultarAsync(GrupoIp, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LimiteIp
            {
                IpGrupo = GrupoIp,
                VentanaInicioUtc = Ahora.AddMinutes(-20),
                Fallidos = 21,
                DesafioRequerido = true,
                BloqueoHastaUtc = Ahora.AddMinutes(-1)
            });
        (await registro.Servicio.ConsultarOrigenAsync(IPAddress.Parse(IpTexto))).Estado
            .Should().Be(EstadoOrigen.Normal);
    }

    [Fact]
    [Hu("HU-018", "E5")]
    public async Task El_bloqueo_caduca_por_tiempo_y_no_hay_purga_ni_borrado()
    {
        var registro = new RegistroDePruebas();
        registro.LimiteIp
            .Setup(r => r.RegistrarFalloAsync(GrupoIp, Ahora, TimeSpan.FromMinutes(15), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LimiteIp
            {
                IpGrupo = GrupoIp,
                VentanaInicioUtc = Ahora.AddMinutes(-30),
                Fallidos = 21,
                DesafioRequerido = true,
                BloqueoHastaUtc = Ahora.AddMinutes(-1)
            });
        registro.Usuarios
            .Setup(r => r.IncrementarIntentoFallidoAsync(IdUsuario, Ahora, TimeSpan.FromMinutes(15), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Usuario
            {
                Id = IdUsuario,
                Correo = Correo,
                IntentosFallidos = 1,
                IntentosVentanaInicioUtc = Ahora
            });

        var estado = await registro.Servicio.RegistrarFalloAsync(
            UsuarioValido() with { BloqueoFinUtc = Ahora.AddMinutes(-1) });

        estado.Estado.Should().Be(EstadoOrigen.Normal);
        registro.LimiteIp.Verify(
            r => r.AplicarEstadoAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<bool>(), It.IsAny<DateTime?>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()),
            Times.Never,
            "sin bloqueo vigente no se escribe un nuevo bloqueo ni desafío");
        registro.Usuarios.Verify(
            r => r.FijarBloqueoAsync(It.IsAny<Guid>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(),
                It.IsAny<RegistroAuditoria>(), It.IsAny<CancellationToken>()),
            Times.Never,
            "el bloqueo de cuenta vencido y la ventana reiniciada no bloquean de nuevo");
        registro.Solicitudes.Should().BeEmpty("no se envía un segundo aviso por el mismo bloqueo");
    }

    [Fact]
    [Hu("HU-018", "E6")]
    public async Task El_desbloqueo_manual_audita_y_no_expone_la_ip_completa()
    {
        var registro = new RegistroDePruebas(ip: IPAddress.Parse("2001:db8:1234:5678:aaaa::1"));

        var exito = await registro.Servicio.DesbloquearAsync(IdUsuario);

        exito.Should().BeTrue();
        registro.Asientos.Should().ContainSingle();
        registro.Asientos[0].Accion.Should().Be("cuenta_desbloqueada");
        registro.Asientos[0].Ip.Should().Be(IPAddress.Parse("2001:db8:1234:5678::"));
        registro.Asientos[0].Detalle.Should().Contain("manual");
    }

    [Theory]
    [InlineData("2001:db8:1234:5678:aaaa::1", "2001:db8:1234:5678::/64")]
    [InlineData("2001:db8:1234:5678:bbbb::2", "2001:db8:1234:5678::/64")]
    [InlineData("203.0.113.42", "203.0.113.42/32")]
    [InlineData("::ffff:203.0.113.42", "203.0.113.42/32")]
    [Hu("HU-018", "E7")]
    public void La_agrupacion_de_ipv6_usa_los_primeros_64_bits_y_la_de_ipv4_es_exacta(
        string ip,
        string esperado)
    {
        ClienteIp.GrupoCidr(IPAddress.Parse(ip)).Should().Be(esperado);
    }

    [Fact]
    [Hu("HU-018", "E7")]
    public void Una_ip_nula_tiene_grupo_estable_y_distinto_de_cualquier_red()
    {
        ClienteIp.GrupoCidr(null).Should().Be("255.255.255.255/32");
        ClienteIp.GrupoRed(null).Should().BeNull();
        ClienteIp.GrupoCidr(null).Should().NotBe(ClienteIp.GrupoCidr(IPAddress.Parse("203.0.113.42")));
    }
}
