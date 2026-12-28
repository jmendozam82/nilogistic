using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Nilogistic.BLL.Interfaces;
using Nilogistic.DTO.Seguridad;
using Nilogistic.DTO.Solicitudes;

namespace Nilogistic.API.Controllers.V1;

/// <summary>
/// Recepción pública de solicitudes de alta (HU-025, HU-026, FT-020, Fase 5 C §9.2).
/// Protegida con el limitador <c>solicitud-alta</c> (5/hora por IP) y Cloudflare Turnstile.
/// </summary>
[ApiController]
[AllowAnonymous]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/solicitudes-alta")]
[Produces("application/json")]
public sealed class SolicitudesAltaController(
    IServicioSolicitudesAlta solicitudesAlta,
    IServicioAntiBot antiBot) : ControllerBase
{
    private const string PoliticaSolicitudAlta = "solicitud-alta";
    private const string CabeceraTurnstile = "X-Turnstile-Token";
    private const int LongitudMaximaToken = 2048;

    /// <summary>Registra una nueva solicitud de alta de Cliente-Profesional en estado Pendiente.</summary>
    [HttpPost]
    [IgnoreAntiforgeryToken]
    [EnableRateLimiting(PoliticaSolicitudAlta)]
    [ProducesResponseType<ResultadoSolicitudAltaResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ResultadoSolicitudAltaResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ResultadoSolicitudAltaResponse>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> SolicitarProfesional(
        [FromBody] CrearSolicitudProfesionalApiRequest solicitud,
        CancellationToken cancelacion)
    {
        var rechazoAntiBot = await VerificarAntiBotAsync(solicitud.TokenAntiBot, cancelacion);
        if (rechazoAntiBot is not null)
        {
            return rechazoAntiBot;
        }

        var resultado = await solicitudesAlta.CrearSolicitudProfesionalAsync(
            new CrearSolicitudProfesionalRequest(
                solicitud.Nombres,
                solicitud.Apellidos,
                solicitud.Correo,
                solicitud.Telefono,
                solicitud.DepartamentoId,
                solicitud.PaisId,
                solicitud.AreaLogisticaId,
                solicitud.AnosExperienciaRango,
                solicitud.LinkedinUrl,
                solicitud.Mensaje,
                solicitud.AceptaTerminosYPrivacidad,
                solicitud.TerminosVersion,
                solicitud.PrivacidadVersion),
            cancelacion);

        return MapearRespuesta(resultado);
    }

    /// <summary>Registra una nueva solicitud de alta de Cliente-Empresa en estado Pendiente (RUC sin verificar).</summary>
    [HttpPost("empresa")]
    [IgnoreAntiforgeryToken]
    [EnableRateLimiting(PoliticaSolicitudAlta)]
    [ProducesResponseType<ResultadoSolicitudAltaResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ResultadoSolicitudAltaResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ResultadoSolicitudAltaResponse>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> SolicitarEmpresa(
        [FromBody] CrearSolicitudEmpresaApiRequest solicitud,
        CancellationToken cancelacion)
    {
        var rechazoAntiBot = await VerificarAntiBotAsync(solicitud.TokenAntiBot, cancelacion);
        if (rechazoAntiBot is not null)
        {
            return rechazoAntiBot;
        }

        var resultado = await solicitudesAlta.CrearSolicitudEmpresaAsync(
            new CrearSolicitudEmpresaRequest(
                solicitud.RazonSocial,
                solicitud.NombreComercial,
                solicitud.Ruc,
                solicitud.AreaLogisticaId,
                solicitud.DepartamentoId,
                solicitud.SitioWeb,
                solicitud.PlanInteres,
                solicitud.ContactoNombre,
                solicitud.ContactoCargo,
                solicitud.Correo,
                solicitud.Telefono,
                solicitud.Mensaje,
                solicitud.AceptaTerminosYPrivacidad,
                solicitud.TerminosVersion,
                solicitud.PrivacidadVersion),
            cancelacion);

        return MapearRespuesta(resultado);
    }

    private async Task<IActionResult?> VerificarAntiBotAsync(
        string? tokenCuerpo,
        CancellationToken cancelacion)
    {
        var token = !string.IsNullOrWhiteSpace(tokenCuerpo)
            ? tokenCuerpo
            : Request.Headers.TryGetValue(CabeceraTurnstile, out var cabecera)
                ? cabecera.ToString()
                : string.Empty;

        if (token.Length > LongitudMaximaToken)
        {
            return BadRequest(CrearProblemaAntiBot(EstadoAntiBot.Rechazado));
        }

        var ipCliente = HttpContext.Connection.RemoteIpAddress?.ToString() ?? string.Empty;
        var verificacion = await antiBot.VerificarAsync(token, ipCliente, cancelacion);
        return verificacion.Estado != EstadoAntiBot.Valido
            ? BadRequest(CrearProblemaAntiBot(verificacion.Estado))
            : null;
    }

    private IActionResult MapearRespuesta(ResultadoSolicitudAltaResponse resultado) =>
        resultado.Estado switch
        {
            EstadoRegistroSolicitud.Creada =>
                Created($"/api/v1/solicitudes-alta/{resultado.SolicitudId}", resultado),
            EstadoRegistroSolicitud.VersionLegalObsoleta =>
                Conflict(resultado),
            EstadoRegistroSolicitud.SinDocumentosLegales =>
                StatusCode(StatusCodes.Status503ServiceUnavailable, resultado),
            _ => BadRequest(resultado)
        };

    private ProblemDetails CrearProblemaAntiBot(EstadoAntiBot estado)
    {
        var detalle = estado == EstadoAntiBot.NoDisponible
            ? "No pudimos completar la verificación del formulario. Inténtalo de nuevo o escríbenos a contacto@nilogistic.com."
            : "No pudimos verificar el formulario. Completa la verificación e inténtalo de nuevo.";

        var problema = new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "No pudimos verificar el formulario.",
            Detail = detalle
        };
        problema.Extensions["correlationId"] = HttpContext.TraceIdentifier;
        return problema;
    }
}
