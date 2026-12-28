using System.Net;
using System.Net.Http.Json;
using AngleSharp.Html.Parser;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Nilogistic.Aplicacion.Tests.Identidad;
using Nilogistic.Aplicacion.Tests.Infraestructura;
using Nilogistic.BLL.Interfaces;
using Nilogistic.DTO.Seguridad;
using Nilogistic.DTO.Solicitudes;
using Nilogistic.Pruebas.Base;

namespace Nilogistic.Aplicacion.Tests.Solicitudes;

/// <summary>
/// Pruebas web y API de solicitudes de alta de Cliente-Empresa (HU-026 E1..E5).
/// </summary>
public class SolicitarAltaEmpresaControllerTests
{
    private const string RutaSeleccion = "/solicitar-alta";
    private const string RutaEmpresa = "/solicitar-alta/empresa";
    private const string RutaGracias = "/solicitar-alta/gracias";
    private const string RutaApiEmpresa = "/api/v1/solicitudes-alta/empresa";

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
        var get = await cliente.GetAsync(RutaEmpresa);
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
        string ruc = "J0310000000001",
        string? sitioWeb = "https://transpacifico.ni",
        string? planInteres = "Empresa Plus") => new()
    {
        ["__RequestVerificationToken"] = tokenCsrf,
        ["RazonSocial"] = "Transportes del Pacífico S.A.",
        ["NombreComercial"] = "TransPacífico",
        ["Ruc"] = ruc,
        ["AreaLogisticaId"] = ServicioSolicitudesAltaFalso.AreaId.ToString(),
        ["DepartamentoId"] = ServicioSolicitudesAltaFalso.DeptoId.ToString(),
        ["SitioWeb"] = sitioWeb ?? string.Empty,
        ["PlanInteres"] = planInteres ?? string.Empty,
        ["ContactoNombre"] = "Roberto Gómez",
        ["ContactoCargo"] = "Gerente General",
        ["Correo"] = "rgomez@transpacifico.ni",
        ["Telefono"] = "+505 2222 3333",
        ["Mensaje"] = "Mensaje de empresa",
        ["AceptaTerminosYPrivacidad"] = "true",
        ["TerminosVersion"] = "1",
        ["PrivacidadVersion"] = "1",
        ["cf-turnstile-response"] = "token-valido"
    };

    [Fact]
    [Hu("HU-026", "E1")]
    public async Task SeleccionMuestraEnlaceAEmpresaYPostValidoRedirigeAGraciasConTipoEmpresa()
    {
        var servicio = new ServicioSolicitudesAltaFalso();
        await using var fabrica = Fabrica(servicio);

        var (cliente, token) = await ClienteConTokenAsync(fabrica);
        var seleccion = await cliente.GetAsync(RutaSeleccion);
        seleccion.StatusCode.Should().Be(HttpStatusCode.OK);
        (await seleccion.Content.ReadAsStringAsync()).Should().Contain("/solicitar-alta/empresa");

        var post = await cliente.PostAsync(RutaEmpresa, new FormUrlEncodedContent(FormularioValido(token)));
        post.StatusCode.Should().Be(HttpStatusCode.Redirect);
        post.Headers.Location?.OriginalString.Should().Be(RutaGracias);
        servicio.LlamadasCrearEmpresa.Should().Be(1);

        var gracias = await cliente.GetAsync(RutaGracias);
        gracias.StatusCode.Should().Be(HttpStatusCode.OK);
        var doc = new HtmlParser().ParseDocument(await gracias.Content.ReadAsStringAsync());
        doc.QuerySelector("#solicitud-alta-confirmada")?.GetAttribute("data-tipo-solicitud").Should().Be("Empresa");
    }

    [Fact]
    [Hu("HU-026", "E2")]
    public async Task RucInvalidoMuestraMensajeEnCampoRuc()
    {
        var servicio = new ServicioSolicitudesAltaFalso
        {
            SiguienteResultado = new ResultadoSolicitudAltaResponse(
                EstadoRegistroSolicitud.ValidacionFallida,
                null,
                "Revisa los campos.",
                [new ErrorCampoDto("Ruc", "El RUC debe tener entre 6 y 30 caracteres (solo letras, números y guiones).")])
        };
        await using var fabrica = Fabrica(servicio);
        var (cliente, token) = await ClienteConTokenAsync(fabrica);

        var post = await cliente.PostAsync(RutaEmpresa, new FormUrlEncodedContent(FormularioValido(token, ruc: "123")));

        post.StatusCode.Should().Be(HttpStatusCode.OK);
        var doc = new HtmlParser().ParseDocument(await post.Content.ReadAsStringAsync());
        doc.QuerySelector("#Ruc")?.ClassList.Contains("is-invalid").Should().BeTrue();
        doc.QuerySelector("#Ruc-error")?.TextContent.Should().Contain("RUC");
    }

    [Fact]
    [Hu("HU-026", "E3")]
    public async Task SitioWebInvalidoSeRechazaConMensajeEnCampo()
    {
        var servicio = new ServicioSolicitudesAltaFalso
        {
            SiguienteResultado = new ResultadoSolicitudAltaResponse(
                EstadoRegistroSolicitud.ValidacionFallida,
                null,
                "Revisa los campos.",
                [new ErrorCampoDto("SitioWeb", "Escribe una URL válida para el sitio web, por ejemplo https://empresa.com.")])
        };
        await using var fabrica = Fabrica(servicio);
        var (cliente, token) = await ClienteConTokenAsync(fabrica);

        var post = await cliente.PostAsync(RutaEmpresa, new FormUrlEncodedContent(FormularioValido(token, sitioWeb: "no-es-url")));

        post.StatusCode.Should().Be(HttpStatusCode.OK);
        var doc = new HtmlParser().ParseDocument(await post.Content.ReadAsStringAsync());
        doc.QuerySelector("#SitioWeb")?.ClassList.Contains("is-invalid").Should().BeTrue();
        doc.QuerySelector("#SitioWeb-error")?.TextContent.Should().Contain("URL válida");
    }

    [Fact]
    [Hu("HU-026", "E4")]
    [Hu("HU-026", "E5")]
    public async Task ApiEmpresaCreaSinPlanYRechazaSinAntiBot()
    {
        var servicio = new ServicioSolicitudesAltaFalso();
        var antiBot = new ServicioAntiBotFalso { Siguiente = EstadoAntiBot.Valido };
        await using var fabrica = Fabrica(servicio, antiBot);
        var cliente = fabrica.ClienteHttps();
        cliente.DefaultRequestHeaders.Add(RemoteIpPruebaStartupFilter.Cabecera, "198.51.100.130");

        var payload = new CrearSolicitudEmpresaApiRequest(
            "Naviera Nica S.A.",
            "NaviNica",
            "J0310000000009",
            ServicioSolicitudesAltaFalso.AreaId,
            null,
            null,
            null,
            "Lucía Vargas",
            "Gerente",
            "lvargas@navinica.ni",
            "+505 2222 4444",
            null,
            true,
            1,
            1,
            "token-valido");

        var ok = await cliente.PostAsJsonAsync(RutaApiEmpresa, payload);
        ok.StatusCode.Should().Be(HttpStatusCode.Created);
        servicio.LlamadasCrearEmpresa.Should().Be(1);

        antiBot.Siguiente = EstadoAntiBot.Rechazado;
        var rechazo = await cliente.PostAsJsonAsync(RutaApiEmpresa, payload);
        rechazo.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        servicio.LlamadasCrearEmpresa.Should().Be(1);
    }
}
