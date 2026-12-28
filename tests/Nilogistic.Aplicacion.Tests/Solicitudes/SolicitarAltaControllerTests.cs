using System.Net;
using System.Net.Http.Json;
using AngleSharp.Html.Parser;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Nilogistic.Aplicacion.Tests.Identidad;
using Nilogistic.Aplicacion.Tests.Infraestructura;
using Nilogistic.BLL.Interfaces;
using Nilogistic.DTO.Catalogos;
using Nilogistic.DTO.Seguridad;
using Nilogistic.DTO.Solicitudes;
using Nilogistic.Pruebas.Base;

namespace Nilogistic.Aplicacion.Tests.Solicitudes;

public sealed class ServicioSolicitudesAltaFalso : IServicioSolicitudesAlta
{
    public static readonly Guid AreaId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    public static readonly Guid DeptoId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    public static readonly Guid TerminosId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public static readonly Guid PrivacidadId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    public int LlamadasCrear { get; private set; }
    public int LlamadasCrearEmpresa { get; private set; }
    public CrearSolicitudProfesionalRequest? UltimaSolicitud { get; private set; }
    public CrearSolicitudEmpresaRequest? UltimaSolicitudEmpresa { get; private set; }

    public ResultadoSolicitudAltaResponse SiguienteResultado { get; set; } = new(
        EstadoRegistroSolicitud.Creada,
        Guid.Parse("33333333-3333-3333-3333-333333333333"),
        "Recibimos tu solicitud de alta.",
        [],
        1,
        1);

    public Task<DatosFormularioProfesionalResponse> ObtenerDatosFormularioProfesionalAsync(
        CancellationToken cancelacion = default) =>
        Task.FromResult(new DatosFormularioProfesionalResponse(
            [new CatalogoValorResponse(AreaId, "areas_logisticas", null, "Transporte", 1, true)],
            [new CatalogoValorResponse(DeptoId, "ubicaciones", null, "Managua", 10, true)],
            RangosExperienciaProfesional.Todos,
            TerminosId,
            1,
            PrivacidadId,
            1,
            true,
            true));

    public Task<DatosFormularioEmpresaResponse> ObtenerDatosFormularioEmpresaAsync(
        CancellationToken cancelacion = default) =>
        Task.FromResult(new DatosFormularioEmpresaResponse(
            [new CatalogoValorResponse(AreaId, "areas_logisticas", null, "Transporte", 1, true)],
            [new CatalogoValorResponse(DeptoId, "ubicaciones", null, "Managua", 10, true)],
            [
                new PlanInteresResponse(Guid.Parse("44444444-4444-4444-4444-444444444444"), "Empresa Básica", null, 3, true),
                new PlanInteresResponse(Guid.Parse("55555555-5555-5555-5555-555555555555"), "Empresa Plus", null, 4, true)
            ],
            TerminosId,
            1,
            PrivacidadId,
            1,
            true,
            true));

    public Task<ResultadoSolicitudAltaResponse> CrearSolicitudProfesionalAsync(
        CrearSolicitudProfesionalRequest solicitud,
        CancellationToken cancelacion = default)
    {
        LlamadasCrear++;
        UltimaSolicitud = solicitud;
        return Task.FromResult(SiguienteResultado);
    }

    public Task<ResultadoSolicitudAltaResponse> CrearSolicitudEmpresaAsync(
        CrearSolicitudEmpresaRequest solicitud,
        CancellationToken cancelacion = default)
    {
        LlamadasCrearEmpresa++;
        UltimaSolicitudEmpresa = solicitud;
        return Task.FromResult(SiguienteResultado);
    }
}

/// <summary>
/// Pruebas web y API de solicitudes de alta de Cliente-Profesional (HU-025 E1..E6).
/// </summary>
public class SolicitarAltaControllerTests
{
    private const string RutaSeleccion = "/solicitar-alta";
    private const string RutaProfesional = "/solicitar-alta/profesional";
    private const string RutaGracias = "/solicitar-alta/gracias";
    private const string RutaApi = "/api/v1/solicitudes-alta";

    private static FabricaAplicacion Fabrica(
        ServicioSolicitudesAltaFalso? solicitudes = null,
        ServicioAntiBotFalso? antiBot = null) => new(servicios: s =>
    {
        s.RemoveAll<IServicioSolicitudesAlta>();
        s.AddScoped<IServicioSolicitudesAlta>(_ => solicitudes ?? new ServicioSolicitudesAltaFalso());
        s.RemoveAll<IServicioAntiBot>();
        s.AddScoped<IServicioAntiBot>(_ => antiBot ?? new ServicioAntiBotFalso());
    });

    private static async Task<(HttpClient Cliente, string Token)> ClienteConTokenAsync(FabricaAplicacion fabrica)
    {
        var cliente = fabrica.ClienteHttps();
        var get = await cliente.GetAsync(RutaProfesional);
        get.StatusCode.Should().Be(HttpStatusCode.OK);
        var html = await get.Content.ReadAsStringAsync();
        var doc = new HtmlParser().ParseDocument(html);
        var token = doc.QuerySelector("input[name='__RequestVerificationToken']")?.GetAttribute("value");
        token.Should().NotBeNullOrWhiteSpace();
        if (get.Headers.TryGetValues("Set-Cookie", out var galletas))
        {
            cliente.DefaultRequestHeaders.Add("Cookie", string.Join("; ", galletas.Select(g => g.Split(';')[0])));
        }

        return (cliente, token!);
    }

    private static Dictionary<string, string> FormularioValido(
        string tokenCsrf,
        string nombres = "Carlos",
        string correo = "carlos@ejemplo.com",
        string? mensaje = "Interés en cadena de suministro",
        bool acepta = true,
        string tokenAntiBot = "token-valido")
    {
        var datos = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = tokenCsrf,
            ["Nombres"] = nombres,
            ["Apellidos"] = "Mendoza",
            ["Correo"] = correo,
            ["Telefono"] = "+505 8888 8888",
            ["DepartamentoId"] = ServicioSolicitudesAltaFalso.DeptoId.ToString(),
            ["AreaLogisticaId"] = ServicioSolicitudesAltaFalso.AreaId.ToString(),
            ["AnosExperienciaRango"] = RangosExperienciaProfesional.CuatroASieteAnos,
            ["LinkedinUrl"] = "https://www.linkedin.com/in/carlos-mendoza",
            ["Mensaje"] = mensaje ?? string.Empty,
            ["TerminosVersion"] = "1",
            ["PrivacidadVersion"] = "1",
            ["cf-turnstile-response"] = tokenAntiBot
        };

        if (acepta)
        {
            datos["AceptaTerminosYPrivacidad"] = "true";
        }

        return datos;
    }

    [Fact]
    [Hu("HU-025", "E1")]
    public async Task SeleccionMuestraOpcionProfesionalYPostValidoRedirigeAGracias()
    {
        var servicio = new ServicioSolicitudesAltaFalso();
        await using var fabrica = Fabrica(servicio);

        var (cliente, token) = await ClienteConTokenAsync(fabrica);
        var seleccion = await cliente.GetAsync(RutaSeleccion);
        seleccion.StatusCode.Should().Be(HttpStatusCode.OK);
        (await seleccion.Content.ReadAsStringAsync()).Should().Contain("/solicitar-alta/profesional");

        var post = await cliente.PostAsync(RutaProfesional, new FormUrlEncodedContent(FormularioValido(token)));
        post.StatusCode.Should().Be(HttpStatusCode.Redirect);
        post.Headers.Location?.OriginalString.Should().Be(RutaGracias);
        servicio.LlamadasCrear.Should().Be(1);

        var gracias = await cliente.GetAsync(RutaGracias);
        gracias.StatusCode.Should().Be(HttpStatusCode.OK);
        var htmlGracias = await gracias.Content.ReadAsStringAsync();
        htmlGracias.Should().Contain("solicitud-alta-confirmada");
        htmlGracias.Should().Contain("solicitud-gracias.js");
    }

    [Fact]
    [Hu("HU-025", "E2")]
    public async Task ErroresDeValidacionDevuelvenResumenYMensajesPorCampo()
    {
        var servicio = new ServicioSolicitudesAltaFalso
        {
            SiguienteResultado = new ResultadoSolicitudAltaResponse(
                EstadoRegistroSolicitud.ValidacionFallida,
                null,
                "Revisa los campos.",
                [
                    new ErrorCampoDto("Correo", "Escribe un correo electrónico válido."),
                    new ErrorCampoDto("Nombres", "Ingresa tus nombres.")
                ])
        };
        await using var fabrica = Fabrica(servicio);
        var (cliente, token) = await ClienteConTokenAsync(fabrica);

        var post = await cliente.PostAsync(
            RutaProfesional,
            new FormUrlEncodedContent(FormularioValido(token, nombres: "", correo: "invalido")));

        post.StatusCode.Should().Be(HttpStatusCode.OK);
        var doc = new HtmlParser().ParseDocument(await post.Content.ReadAsStringAsync());
        doc.QuerySelector("#resumen-errores-servidor").Should().NotBeNull();
        doc.QuerySelector("#Correo")?.ClassList.Contains("is-invalid").Should().BeTrue();
        doc.QuerySelector("#Correo")?.GetAttribute("aria-invalid").Should().Be("true");
        doc.QuerySelector("#Correo-error")?.TextContent.Should().Contain("correo electrónico válido");
    }

    [Fact]
    [Hu("HU-025", "E3")]
    public async Task SinConsentimientoExplicaMotivoYNoRedirige()
    {
        var servicio = new ServicioSolicitudesAltaFalso
        {
            SiguienteResultado = new ResultadoSolicitudAltaResponse(
                EstadoRegistroSolicitud.ConsentimientoRequerido,
                null,
                "Debes aceptar los Términos y condiciones.",
                [new ErrorCampoDto("AceptaTerminosYPrivacidad", "Debes aceptar los Términos y condiciones y la Política de privacidad.")])
        };
        await using var fabrica = Fabrica(servicio);
        var (cliente, token) = await ClienteConTokenAsync(fabrica);

        var post = await cliente.PostAsync(
            RutaProfesional,
            new FormUrlEncodedContent(FormularioValido(token, acepta: false)));

        post.StatusCode.Should().Be(HttpStatusCode.OK);
        var doc = new HtmlParser().ParseDocument(await post.Content.ReadAsStringAsync());
        doc.QuerySelector("#resumen-errores-servidor")?.TextContent
            .Should().Contain("Debes aceptar los Términos y condiciones");
        doc.QuerySelector("#AceptaTerminosYPrivacidad")?.ClassList.Contains("is-invalid").Should().BeTrue();
    }

    [Fact]
    [Hu("HU-025", "E4")]
    public async Task AntiBotInvalidoNoEjecutaServicioYSextaSolicitudDevuelve429()
    {
        var servicio = new ServicioSolicitudesAltaFalso();
        var antiBot = new ServicioAntiBotFalso { Siguiente = EstadoAntiBot.Rechazado };
        await using var fabrica = Fabrica(servicio, antiBot);
        var (cliente, token) = await ClienteConTokenAsync(fabrica);
        cliente.DefaultRequestHeaders.Add(RemoteIpPruebaStartupFilter.Cabecera, "198.51.100.120");

        var rechazoBot = await cliente.PostAsync(
            RutaProfesional,
            new FormUrlEncodedContent(FormularioValido(token, tokenAntiBot: "invalido")));

        rechazoBot.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        servicio.LlamadasCrear.Should().Be(0);

        antiBot.Siguiente = EstadoAntiBot.Valido;
        for (var i = 0; i < 4; i++)
        {
            var r = await cliente.PostAsync(RutaProfesional, new FormUrlEncodedContent(FormularioValido(token)));
            r.StatusCode.Should().Be(HttpStatusCode.Redirect);
        }

        var sexta = await cliente.PostAsync(RutaProfesional, new FormUrlEncodedContent(FormularioValido(token)));
        sexta.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    [Hu("HU-025", "E5")]
    public async Task VistaCodificaEtiquetasMaliciosasSinInyectarScripts()
    {
        var servicio = new ServicioSolicitudesAltaFalso
        {
            SiguienteResultado = new ResultadoSolicitudAltaResponse(
                EstadoRegistroSolicitud.ValidacionFallida,
                null,
                "Error",
                [new ErrorCampoDto("Correo", "Correo inválido")])
        };
        await using var fabrica = Fabrica(servicio);
        var (cliente, token) = await ClienteConTokenAsync(fabrica);

        var post = await cliente.PostAsync(
            RutaProfesional,
            new FormUrlEncodedContent(FormularioValido(token, mensaje: "<script>window.__xss=1;</script>")));

        post.StatusCode.Should().Be(HttpStatusCode.OK);
        var doc = new HtmlParser().ParseDocument(await post.Content.ReadAsStringAsync());
        doc.QuerySelectorAll("script")
            .Any(s => s.TextContent.Contains("__xss", StringComparison.Ordinal))
            .Should().BeFalse("Razor debe codificar el HTML ingresado sin ejecutarlo");
    }

    [Fact]
    [Hu("HU-025", "E6")]
    public async Task ApiRecibeSolicitudesRepetidasYValidaAntiBot()
    {
        var servicio = new ServicioSolicitudesAltaFalso();
        var antiBot = new ServicioAntiBotFalso { Siguiente = EstadoAntiBot.Valido };
        await using var fabrica = Fabrica(servicio, antiBot);
        var cliente = fabrica.ClienteHttps();
        cliente.DefaultRequestHeaders.Add(RemoteIpPruebaStartupFilter.Cabecera, "198.51.100.121");

        var payload = new CrearSolicitudProfesionalApiRequest(
            "Elena",
            "Gómez",
            "elena@ejemplo.com",
            "+505 8888 7777",
            ServicioSolicitudesAltaFalso.DeptoId,
            null,
            ServicioSolicitudesAltaFalso.AreaId,
            RangosExperienciaProfesional.UnoATresAnos,
            null,
            null,
            true,
            1,
            1,
            "token-valido");

        var primera = await cliente.PostAsJsonAsync(RutaApi, payload);
        var segunda = await cliente.PostAsJsonAsync(RutaApi, payload);

        primera.StatusCode.Should().Be(HttpStatusCode.Created);
        segunda.StatusCode.Should().Be(HttpStatusCode.Created);
        servicio.LlamadasCrear.Should().Be(2);
    }
}
