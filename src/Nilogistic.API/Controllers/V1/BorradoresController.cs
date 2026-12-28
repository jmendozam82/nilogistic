using System.Security.Claims;
using System.Text.Json;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using Nilogistic.BLL.Interfaces;
using Nilogistic.DTO.Borradores;
using Nilogistic.Utility.Borradores;
using Nilogistic.Utility.Seguridad;

namespace Nilogistic.API.Controllers.V1;

/// <summary>
/// Guardado automático, recuperación y descarte de borradores propios (HU-071, Fase 5 C §9.2).
/// Conserva la validación antifalsificación global (CSRF) mediante la cabecera
/// <c>RequestVerificationToken</c> y filtra siempre por el <c>UsuarioId</c> autenticado (<c>E4</c>).
/// </summary>
[ApiController]
[Authorize(Roles = RolesEditor)]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/borradores")]
[Produces("application/json")]
public sealed class BorradoresController(
    IServicioBorradores borradores,
    IWebHostEnvironment entorno) : ControllerBase
{
    public const string RolesEditor = $"{NombresRol.Gerente},{NombresRol.Administrador}";

    /// <summary>Guarda o actualiza el borrador automático del usuario autenticado.</summary>
    [HttpPut("{clave}")]
    [ProducesResponseType<ResultadoGuardarBorradorResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Guardar(
        string clave,
        [FromBody] GuardarBorradorApiRequest solicitud,
        CancellationToken cancelacion)
    {
        if (!ClavesFormularioBorrador.EsPermitida(clave, !entorno.IsProduction()))
        {
            return NotFound();
        }

        if (!TryObtenerUsuarioId(out var usuarioId))
        {
            return Unauthorized();
        }

        if (solicitud.Contenido.ValueKind != JsonValueKind.Object)
        {
            return BadRequest(CrearProblema(
                "Contenido de borrador inválido",
                "El contenido del borrador debe enviarse como objeto JSON.",
                "contenido_invalido"));
        }

        var resultado = await borradores.GuardarAsync(
            new GuardarBorradorRequest(
                usuarioId,
                clave,
                solicitud.EntidadId,
                solicitud.Contenido.GetRawText(),
                solicitud.VersionBase),
            cancelacion);

        return resultado.Estado switch
        {
            EstadoGuardadoBorrador.Guardado => Ok(resultado),
            EstadoGuardadoBorrador.TamanoExcedido => BadRequest(CrearProblema(
                "El borrador excede el tamaño máximo",
                resultado.Mensaje ?? ConstantesBorradores.MensajeTamanoExcedido,
                "tamano_excedido")),
            _ => BadRequest(CrearProblema(
                "Borrador inválido",
                resultado.Mensaje ?? "Los datos del borrador no son válidos.",
                "borrador_invalido"))
        };
    }

    /// <summary>Recupera el borrador automático vigente del usuario autenticado.</summary>
    [HttpGet("{clave}")]
    [ProducesResponseType<BorradorApiResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Obtener(
        string clave,
        [FromQuery] Guid? entidadId = null,
        [FromQuery] string? versionActual = null,
        CancellationToken cancelacion = default)
    {
        if (!ClavesFormularioBorrador.EsPermitida(clave, !entorno.IsProduction()))
        {
            return NotFound();
        }

        if (!TryObtenerUsuarioId(out var usuarioId))
        {
            return Unauthorized();
        }

        var borrador = await borradores.ObtenerAsync(
            usuarioId,
            clave,
            entidadId,
            versionActual,
            cancelacion);

        if (borrador is null)
        {
            return NoContent();
        }

        using var documento = JsonDocument.Parse(borrador.Contenido);
        var respuesta = new BorradorApiResponse(
            borrador.Id,
            borrador.ClaveFormulario,
            borrador.EntidadId,
            documento.RootElement.Clone(),
            borrador.VersionBase,
            borrador.ActualizadoUtc,
            borrador.ExpiraUtc,
            borrador.TieneConflicto,
            borrador.VersionActual);

        return Ok(respuesta);
    }

    /// <summary>Descarta el borrador automático propio tras guardar definitivamente o cancelar.</summary>
    [HttpPost("{clave}/descartar")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Descartar(
        string clave,
        [FromBody] DescartarBorradorApiRequest? solicitud = null,
        CancellationToken cancelacion = default)
    {
        if (!ClavesFormularioBorrador.EsPermitida(clave, !entorno.IsProduction()))
        {
            return NotFound();
        }

        if (!TryObtenerUsuarioId(out var usuarioId))
        {
            return Unauthorized();
        }

        var descartado = await borradores.DescartarAsync(
            usuarioId,
            clave,
            solicitud?.EntidadId,
            cancelacion);

        return Ok(new { descartado });
    }

    private bool TryObtenerUsuarioId(out Guid usuarioId)
    {
        var valor = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(valor, out usuarioId) && usuarioId != Guid.Empty;
    }

    private static ProblemDetails CrearProblema(string titulo, string detalle, string codigo)
    {
        var problema = new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = titulo,
            Detail = detalle
        };
        problema.Extensions["codigo"] = codigo;
        return problema;
    }
}
