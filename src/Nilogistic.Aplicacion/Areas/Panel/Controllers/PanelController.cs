using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nilogistic.Aplicacion.Models.Panel;
using Nilogistic.BLL.Interfaces;
using Nilogistic.Utility.Borradores;
using Nilogistic.Utility.Seguridad;

namespace Nilogistic.Aplicacion.Areas.Panel.Controllers;

/// <summary>
/// Inicio del panel (HU-014 A6, SUP-7) y demostración verificable de borradores automáticos
/// (HU-071 SUP-6, 404 en Producción mientras llegan HU-048, HU-055 y HU-059).
/// </summary>
[Area("Panel")]
[Authorize]
public sealed class PanelController(
    IServicioBorradores borradores,
    IWebHostEnvironment entorno) : Controller
{
    public const string RutaDemoBorrador = "/admin/borrador-demo";

    [HttpGet("/admin")]
    public IActionResult Index() => View();

    [HttpGet(RutaDemoBorrador)]
    [Authorize(Roles = $"{NombresRol.Gerente},{NombresRol.Administrador}")]
    public IActionResult BorradorDemo(string? versionActual = "v1", Guid? entidadId = null)
    {
        if (entorno.IsProduction())
        {
            return NotFound();
        }

        ViewData["Migas"] = new[] { ("Panel", "/admin"), ("Borrador automático (demo)", string.Empty) };

        return View(new BorradorDemoViewModel
        {
            Titulo = "Artículo logístico de prueba",
            Resumen = "Resumen inicial del contenido guardado en servidor.",
            Contenido = "Texto base inicial para probar autoguardado, conflicto y recuperación.",
            VersionActual = string.IsNullOrWhiteSpace(versionActual) ? "v1" : versionActual.Trim(),
            EntidadId = entidadId,
            GuardadoDefinitivo = TempData["BorradorDemoGuardado"] as bool? == true
        });
    }

    [HttpPost(RutaDemoBorrador)]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{NombresRol.Gerente},{NombresRol.Administrador}")]
    public async Task<IActionResult> GuardarDefinitivoDemo(
        BorradorDemoViewModel modelo,
        CancellationToken cancelacion)
    {
        if (entorno.IsProduction())
        {
            return NotFound();
        }

        var valorUsuario = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (Guid.TryParse(valorUsuario, out var usuarioId) && usuarioId != Guid.Empty)
        {
            await borradores.DescartarAsync(
                usuarioId,
                ClavesFormularioBorrador.DemoBorrador,
                modelo.EntidadId,
                cancelacion);
        }

        TempData["BorradorDemoGuardado"] = true;
        return RedirectToAction(nameof(BorradorDemo), new
        {
            versionActual = string.IsNullOrWhiteSpace(modelo.VersionActual) ? "v1" : modelo.VersionActual.Trim(),
            entidadId = modelo.EntidadId
        });
    }
}
