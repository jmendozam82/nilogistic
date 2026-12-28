using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AngleSharp.Html.Parser;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Nilogistic.Aplicacion.Tests.Identidad;
using Nilogistic.Aplicacion.Tests.Infraestructura;
using Nilogistic.BLL.Borradores;
using Nilogistic.BLL.Interfaces;
using Nilogistic.BLL.Servicios;
using Nilogistic.DAL.Interfaces.Borradores;
using Nilogistic.DTO.Borradores;
using Nilogistic.DTO.Identidad;
using Nilogistic.Entity.Borradores;
using Nilogistic.Pruebas.Base;
using Nilogistic.Utility.Borradores;
using Nilogistic.Utility.Contratos;
using Nilogistic.Utility.Seguridad;

namespace Nilogistic.Aplicacion.Tests.Borradores;

/// <summary>
/// Pruebas web y API de borradores automáticos (HU-071 E1..E6): cookie de sesión, respuestas 401/403
/// en <c>/api/</c>, protección CSRF, expiración de sesión con recuperación al volver (<c>E2</c>),
/// conflicto de versión (<c>E3</c>), aislamiento (<c>E4</c>), descarte (<c>E5</c>) y límite de 1 MB (<c>E6</c>).
/// </summary>
public class BorradoresControllerTests
{
    private const string RutaLogin = "/cuenta/iniciar-sesion";
    private const string RutaDemo = "/admin/borrador-demo";
    private const string RutaApiDemo = "/api/v1/borradores/demo-borrador";
    private const string RutaApiPost = "/api/v1/borradores/post";

    private sealed class RelojPrueba : IRelojUtc
    {
        public DateTime AhoraUtc { get; set; } = new(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);
    }

    private sealed class RepositorioBorradoresEnMemoria : IRepositorioBorradores
    {
        private readonly ConcurrentDictionary<(Guid UsuarioId, string Clave, Guid? EntidadId), Borrador> _almacen = new();

        public Task<Borrador> GuardarAsync(Borrador borrador, CancellationToken cancelacion = default)
        {
            var clave = (borrador.UsuarioId, borrador.ClaveFormulario, borrador.EntidadId);
            var id = _almacen.TryGetValue(clave, out var previo) ? previo.Id : Guid.NewGuid();
            var copia = new Borrador
            {
                Id = id,
                UsuarioId = borrador.UsuarioId,
                ClaveFormulario = borrador.ClaveFormulario,
                EntidadId = borrador.EntidadId,
                Contenido = borrador.Contenido,
                VersionBase = borrador.VersionBase,
                ActualizadoUtc = borrador.ActualizadoUtc,
                ExpiraUtc = borrador.ExpiraUtc
            };
            _almacen[clave] = copia;
            return Task.FromResult(copia);
        }

        public Task<Borrador?> ObtenerAsync(
            Guid usuarioId,
            string claveFormulario,
            Guid? entidadId,
            CancellationToken cancelacion = default)
        {
            _almacen.TryGetValue((usuarioId, claveFormulario, entidadId), out var encontrado);
            return Task.FromResult(encontrado);
        }

        public Task<bool> DescartarAsync(
            Guid usuarioId,
            string claveFormulario,
            Guid? entidadId,
            CancellationToken cancelacion = default) =>
            Task.FromResult(_almacen.TryRemove((usuarioId, claveFormulario, entidadId), out _));

        public Task<int> LimpiarExpiradosAsync(DateTime ahoraUtc, CancellationToken cancelacion = default)
        {
            var vencidos = _almacen.Where(x => x.Value.ExpiraUtc <= ahoraUtc).Select(x => x.Key).ToList();
            foreach (var clave in vencidos)
            {
                _almacen.TryRemove(clave, out _);
            }
            return Task.FromResult(vencidos.Count);
        }
    }

    private static FabricaAplicacion Fabrica(
        ServicioAutenticacionFalso autenticar,
        string entorno = "Staging",
        RepositorioBorradoresEnMemoria? repo = null)
    {
        var almacenamiento = repo ?? new RepositorioBorradoresEnMemoria();
        var reloj = new RelojPrueba();

        return new FabricaAplicacion(
            entorno: entorno,
            servicios: s =>
            {
                s.RemoveAll<IServicioAutenticacion>();
                s.AddScoped<IServicioAutenticacion>(_ => autenticar);
                s.RemoveAll<IServicioBloqueoAcceso>();
                s.AddScoped<IServicioBloqueoAcceso>(_ => new ServicioBloqueoAccesoFalso());
                s.RemoveAll<IServicioAntiBot>();
                s.AddScoped<IServicioAntiBot>(_ => new ServicioAntiBotFalso());
                s.RemoveAll<IRepositorioBorradores>();
                s.AddSingleton<IRepositorioBorradores>(almacenamiento);
                s.RemoveAll<IRelojUtc>();
                s.AddSingleton<IRelojUtc>(reloj);
                s.RemoveAll<IServicioBorradores>();
                s.AddScoped<IServicioBorradores, ServicioBorradores>();
            });
    }

    private static void CombinarCookies(
        Dictionary<string, string> cookies,
        HttpResponseMessage respuesta,
        HttpClient cliente)
    {
        if (!respuesta.Headers.TryGetValues("Set-Cookie", out var valores))
        {
            return;
        }

        foreach (var cabecera in valores)
        {
            var par = cabecera.Split(';', 2)[0];
            var eq = par.IndexOf('=');
            if (eq > 0)
            {
                cookies[par[..eq]] = par[(eq + 1)..];
            }
        }

        cliente.DefaultRequestHeaders.Remove("Cookie");
        cliente.DefaultRequestHeaders.Add("Cookie", string.Join("; ", cookies.Select(kv => $"{kv.Key}={kv.Value}")));
    }

    private static async Task<(HttpClient Cliente, string TokenCsrf, Dictionary<string, string> Cookies)>
        AutenticarYObtenerTokenDemoAsync(
            FabricaAplicacion fabrica,
            ServicioAutenticacionFalso auth,
            Guid usuarioId,
            string rol,
            TimeSpan? duracion = null,
            bool abrirDemoParaCsrf = true)
    {
        var cookies = new Dictionary<string, string>(StringComparer.Ordinal);
        var cliente = fabrica.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = false
        });

        var getLogin = await cliente.GetAsync(RutaLogin);
        getLogin.StatusCode.Should().Be(HttpStatusCode.OK);
        CombinarCookies(cookies, getLogin, cliente);

        var htmlLogin = await getLogin.Content.ReadAsStringAsync();
        var tokenLogin = new HtmlParser().ParseDocument(htmlLogin)
            .QuerySelector("input[name='__RequestVerificationToken']")?.GetAttribute("value");

        auth.Siguiente = new ResultadoInicioSesionDto(
            EstadoInicioSesion.Correcto,
            UsuarioId: usuarioId,
            Correo: "editor@nilogistic.com",
            TipoCuenta: rol,
            AreaPorDefecto: "/admin",
            DuracionSesion: duracion ?? TimeSpan.FromHours(8));

        var postLogin = await cliente.PostAsync(RutaLogin, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = tokenLogin!,
            ["Correo"] = "editor@nilogistic.com",
            ["Contrasena"] = "ClaveEditorSegura2026!"
        }));
        postLogin.StatusCode.Should().Be(HttpStatusCode.Redirect);
        CombinarCookies(cookies, postLogin, cliente);

        if (!abrirDemoParaCsrf)
        {
            return (cliente, tokenLogin!, cookies);
        }

        var getDemo = await cliente.GetAsync(RutaDemo);
        getDemo.StatusCode.Should().Be(HttpStatusCode.OK);
        CombinarCookies(cookies, getDemo, cliente);

        var docDemo = new HtmlParser().ParseDocument(await getDemo.Content.ReadAsStringAsync());
        var tokenDemo = docDemo.QuerySelector("input[name='__RequestVerificationToken']")?.GetAttribute("value");
        tokenDemo.Should().NotBeNullOrWhiteSpace();
        docDemo.QuerySelector("[aria-live='polite']").Should().NotBeNull("la interfaz debe anunciar el estado del borrador");

        return (cliente, tokenDemo!, cookies);
    }

    private static HttpRequestMessage CrearPutConCsrf(string ruta, string tokenCsrf, object cuerpo)
    {
        var peticion = new HttpRequestMessage(HttpMethod.Put, ruta)
        {
            Content = JsonContent.Create(cuerpo)
        };
        peticion.Headers.Add("RequestVerificationToken", tokenCsrf);
        return peticion;
    }

    private static HttpRequestMessage CrearPostConCsrf(string ruta, string tokenCsrf, object cuerpo)
    {
        var peticion = new HttpRequestMessage(HttpMethod.Post, ruta)
        {
            Content = JsonContent.Create(cuerpo)
        };
        peticion.Headers.Add("RequestVerificationToken", tokenCsrf);
        return peticion;
    }

    [Fact]
    [Hu("HU-071", "E1")]
    public async Task PutBorradorValidoConCsrfGuardaYGetRecuperaSinErrores()
    {
        var auth = new ServicioAutenticacionFalso();
        await using var fabrica = Fabrica(auth);
        var (cliente, tokenCsrf, _) = await AutenticarYObtenerTokenDemoAsync(
            fabrica, auth, Guid.NewGuid(), NombresRol.Gerente);

        var putSinCsrf = await cliente.PutAsJsonAsync(RutaApiDemo, new
        {
            entidadId = (Guid?)null,
            versionBase = "v1",
            contenido = new { titulo = "Sin token" }
        });
        putSinCsrf.StatusCode.Should().Be(HttpStatusCode.BadRequest, "el endpoint autenticado exige CSRF");

        using var reqPut = CrearPutConCsrf(RutaApiDemo, tokenCsrf, new
        {
            entidadId = (Guid?)null,
            versionBase = "v1",
            contenido = new { titulo = "Mi título editado", contenido = "Cuerpo largo" }
        });
        var resPut = await cliente.SendAsync(reqPut);
        resPut.StatusCode.Should().Be(HttpStatusCode.OK);
        var guardado = await resPut.Content.ReadFromJsonAsync<ResultadoGuardarBorradorResponse>();
        guardado!.Estado.Should().Be(EstadoGuardadoBorrador.Guardado);
        guardado.Mensaje.Should().Be("Borrador guardado");

        var resGet = await cliente.GetAsync(RutaApiDemo + "?versionActual=v1");
        resGet.StatusCode.Should().Be(HttpStatusCode.OK);
        var recuperado = await resGet.Content.ReadFromJsonAsync<BorradorApiResponse>();
        recuperado!.TieneConflicto.Should().BeFalse();
        recuperado.Contenido.GetProperty("titulo").GetString().Should().Be("Mi título editado");
    }

    [Fact]
    [Hu("HU-071", "E2")]
    public async Task ExpiracionDeSesionDevuelve401EnApiYTrasReautenticarEnRetornoRecuperaBorrador()
    {
        var auth = new ServicioAutenticacionFalso();
        var repo = new RepositorioBorradoresEnMemoria();
        var usuarioId = Guid.NewGuid();
        await using var fabrica = Fabrica(auth, repo: repo);

        var (cliente, tokenCsrf, cookies) = await AutenticarYObtenerTokenDemoAsync(
            fabrica, auth, usuarioId, NombresRol.Gerente, duracion: TimeSpan.FromSeconds(2));

        using var putAntes = CrearPutConCsrf(RutaApiPost, tokenCsrf, new
        {
            entidadId = (Guid?)null,
            versionBase = "v1",
            contenido = new { titulo = "Trabajo previo a expiración" }
        });
        (await cliente.SendAsync(putAntes)).StatusCode.Should().Be(HttpStatusCode.OK);

        await Task.Delay(2200);

        using var putExpirado = CrearPutConCsrf(RutaApiPost, tokenCsrf, new
        {
            entidadId = (Guid?)null,
            versionBase = "v1",
            contenido = new { titulo = "Cambio tras expirar" }
        });
        var respuestaApiExpirada = await cliente.SendAsync(putExpirado);
        respuestaApiExpirada.StatusCode.Should().Be(
            HttpStatusCode.Unauthorized,
            "una sesión expirada debe devolver 401 al cliente JS para conservar respaldo local");

        var demoExpirado = await cliente.GetAsync(RutaDemo);
        demoExpirado.StatusCode.Should().Be(HttpStatusCode.Redirect);
        var rutaRedireccion = demoExpirado.Headers.Location!;
        var pathYQuery = rutaRedireccion.IsAbsoluteUri ? rutaRedireccion.PathAndQuery : rutaRedireccion.ToString();
        pathYQuery.Should().StartWith($"{RutaLogin}?retorno=");

        var getLogin = await cliente.GetAsync(RutaLogin);
        CombinarCookies(cookies, getLogin, cliente);
        var tokenNuevo = new HtmlParser().ParseDocument(await getLogin.Content.ReadAsStringAsync())
            .QuerySelector("input[name='__RequestVerificationToken']")?.GetAttribute("value");

        auth.Siguiente = new ResultadoInicioSesionDto(
            EstadoInicioSesion.Correcto,
            UsuarioId: usuarioId,
            Correo: "editor@nilogistic.com",
            TipoCuenta: NombresRol.Gerente,
            AreaPorDefecto: "/admin",
            DuracionSesion: TimeSpan.FromHours(8));

        var reLogin = await cliente.PostAsync(RutaLogin, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = tokenNuevo!,
            ["Correo"] = "editor@nilogistic.com",
            ["Contrasena"] = "ClaveEditorSegura2026!",
            ["Retorno"] = RutaDemo
        }));
        reLogin.StatusCode.Should().Be(HttpStatusCode.Redirect);
        reLogin.Headers.Location!.ToString().Should().Be(RutaDemo);
        CombinarCookies(cookies, reLogin, cliente);

        var recuperacion = await cliente.GetAsync(RutaApiPost);
        recuperacion.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await recuperacion.Content.ReadFromJsonAsync<BorradorApiResponse>();
        dto!.Contenido.GetProperty("titulo").GetString().Should().Be("Trabajo previo a expiración");
    }

    [Fact]
    [Hu("HU-071", "E3")]
    public async Task GetBorradorConVersionActualDistintaReportaConflicto()
    {
        var auth = new ServicioAutenticacionFalso();
        await using var fabrica = Fabrica(auth);
        var (cliente, tokenCsrf, _) = await AutenticarYObtenerTokenDemoAsync(
            fabrica, auth, Guid.NewGuid(), NombresRol.Administrador);

        var entidadId = Guid.NewGuid();
        using var put = CrearPutConCsrf(RutaApiPost, tokenCsrf, new
        {
            entidadId,
            versionBase = "v1",
            contenido = new { titulo = "Edición antigua" }
        });
        (await cliente.SendAsync(put)).StatusCode.Should().Be(HttpStatusCode.OK);

        var res = await cliente.GetAsync($"{RutaApiPost}?entidadId={entidadId}&versionActual=v2");
        res.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await res.Content.ReadFromJsonAsync<BorradorApiResponse>();
        dto!.TieneConflicto.Should().BeTrue();
        dto.VersionBase.Should().Be("v1");
        dto.VersionActual.Should().Be("v2");
    }

    [Fact]
    [Hu("HU-071", "E4")]
    public async Task UsuarioDistintoNoVeBorradorAjenoYClienteProfesionalRecibe403()
    {
        var auth = new ServicioAutenticacionFalso();
        var repo = new RepositorioBorradoresEnMemoria();
        await using var fabrica = Fabrica(auth, repo: repo);

        var (clienteA, tokenA, _) = await AutenticarYObtenerTokenDemoAsync(
            fabrica, auth, Guid.NewGuid(), NombresRol.Gerente);
        using var putA = CrearPutConCsrf(RutaApiPost, tokenA, new
        {
            entidadId = (Guid?)null,
            versionBase = "v1",
            contenido = new { titulo = "Solo de Editor A" }
        });
        (await clienteA.SendAsync(putA)).StatusCode.Should().Be(HttpStatusCode.OK);

        var (clienteB, tokenB, _) = await AutenticarYObtenerTokenDemoAsync(
            fabrica, auth, Guid.NewGuid(), NombresRol.Administrador);
        var getB = await clienteB.GetAsync(RutaApiPost);
        getB.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var descartarB = CrearPostConCsrf($"{RutaApiPost}/descartar", tokenB, new { entidadId = (Guid?)null });
        var resDescartarB = await clienteB.SendAsync(descartarB);
        resDescartarB.StatusCode.Should().Be(HttpStatusCode.OK);
        var jsonB = await resDescartarB.Content.ReadFromJsonAsync<JsonElement>();
        jsonB.GetProperty("descartado").GetBoolean().Should().BeFalse();

        var (clienteProfesional, _, _) = await AutenticarYObtenerTokenDemoAsync(
            fabrica, auth, Guid.NewGuid(), NombresRol.Profesional, abrirDemoParaCsrf: false);
        var accesoProhibido = await clienteProfesional.GetAsync(RutaApiPost);
        accesoProhibido.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    [Hu("HU-071", "E5")]
    public async Task DescartarYGuardadoDefinitivoEliminanElBorrador()
    {
        var auth = new ServicioAutenticacionFalso();
        var repo = new RepositorioBorradoresEnMemoria();
        await using var fabrica = Fabrica(auth, repo: repo);
        var (cliente, tokenCsrf, _) = await AutenticarYObtenerTokenDemoAsync(
            fabrica, auth, Guid.NewGuid(), NombresRol.Gerente);

        using var put = CrearPutConCsrf(RutaApiDemo, tokenCsrf, new
        {
            entidadId = (Guid?)null,
            versionBase = "v1",
            contenido = new { titulo = "Borrador a publicar" }
        });
        (await cliente.SendAsync(put)).StatusCode.Should().Be(HttpStatusCode.OK);

        var postDefinitivo = await cliente.PostAsync(RutaDemo, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = tokenCsrf,
            ["Titulo"] = "Publicado",
            ["Resumen"] = "Resumen",
            ["Contenido"] = "Contenido",
            ["VersionActual"] = "v1"
        }));
        postDefinitivo.StatusCode.Should().Be(HttpStatusCode.Redirect);

        var trasGuardar = await cliente.GetAsync(RutaApiDemo);
        trasGuardar.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    [Hu("HU-071", "E6")]
    public async Task PutMayorAUnMegabyteDevuelve400ConAvisoDeGuardadoDefinitivoYProduccionOcultaDemo()
    {
        var auth = new ServicioAutenticacionFalso();
        await using var fabrica = Fabrica(auth);
        var (cliente, tokenCsrf, _) = await AutenticarYObtenerTokenDemoAsync(
            fabrica, auth, Guid.NewGuid(), NombresRol.Gerente);

        var cuerpoGrande = new string('x', ConstantesBorradores.TamanoMaximoBytes + 100);
        using var putGrande = CrearPutConCsrf(RutaApiPost, tokenCsrf, new
        {
            entidadId = (Guid?)null,
            versionBase = "v1",
            contenido = new { texto = cuerpoGrande }
        });
        var resGrande = await cliente.SendAsync(putGrande);
        resGrande.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var jsonError = await resGrande.Content.ReadAsStringAsync();
        Encoding.UTF8.GetByteCount(jsonError).Should().BeGreaterThan(0);
        jsonError.Should().Contain("tamano_excedido");

        var authProd = new ServicioAutenticacionFalso();
        await using var fabricaProd = Fabrica(authProd, entorno: "Production");
        var (clienteProd, _, _) = await AutenticarYObtenerTokenDemoAsync(
            fabricaProd, authProd, Guid.NewGuid(), NombresRol.Administrador, abrirDemoParaCsrf: false);
        (await clienteProd.GetAsync(RutaDemo)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await clienteProd.GetAsync(RutaApiDemo)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
