using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Nilogistic.Aplicacion.Models.Solicitudes;
using Nilogistic.Aplicacion.Seguridad;
using Nilogistic.BLL.Interfaces;
using Nilogistic.DTO.Solicitudes;

namespace Nilogistic.Aplicacion.Areas.Publico.Controllers;

/// <summary>
/// Flujo público de solicitud de alta (P11, P12 y P14; HU-025).
/// El envío POST protege contra CSRF (filtro global + atributo explícito), anti-bot
/// (<see cref="ValidarAntiBotAttribute"/>) y límite de frecuencia (<c>solicitud-alta</c>: 5/h por IP).
/// </summary>
[Area("Publico")]
[AllowAnonymous]
public sealed class SolicitarAltaController(IServicioSolicitudesAlta solicitudesAlta) : Controller
{
    public const string RutaSeleccion = "/solicitar-alta";
    public const string RutaProfesional = "/solicitar-alta/profesional";
    public const string RutaGracias = "/solicitar-alta/gracias";

    [HttpGet(RutaSeleccion)]
    public IActionResult Index() => View();

    [HttpGet(RutaProfesional)]
    public async Task<IActionResult> Profesional(CancellationToken cancelacion)
    {
        var datos = await solicitudesAlta.ObtenerDatosFormularioProfesionalAsync(cancelacion);
        var modelo = new SolicitudProfesionalViewModel();
        CargarDatosEnModelo(modelo, datos);
        return View(modelo);
    }

    [HttpPost(RutaProfesional)]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(PoliticasLimiteFrecuencia.SolicitudAlta)]
    [ValidarAntiBot]
    public async Task<IActionResult> EnviarProfesional(
        SolicitudProfesionalViewModel modelo,
        CancellationToken cancelacion)
    {
        var resultado = await solicitudesAlta.CrearSolicitudProfesionalAsync(
            new CrearSolicitudProfesionalRequest(
                modelo.Nombres,
                modelo.Apellidos,
                modelo.Correo,
                modelo.Telefono,
                modelo.DepartamentoId,
                null,
                modelo.AreaLogisticaId,
                modelo.AnosExperienciaRango,
                modelo.LinkedinUrl,
                modelo.Mensaje,
                modelo.AceptaTerminosYPrivacidad,
                modelo.TerminosVersion,
                modelo.PrivacidadVersion),
            cancelacion);

        if (resultado.Estado == EstadoRegistroSolicitud.Creada)
        {
            TempData["SolicitudAltaEnviada"] = true;
            TempData["SolicitudAltaTipo"] = "Profesional";
            return RedirectToAction(nameof(Gracias));
        }

        ModelState.Clear();
        if (resultado.Errores.Count > 0)
        {
            foreach (var error in resultado.Errores)
            {
                ModelState.AddModelError(error.Campo, error.Mensaje);
            }
        }
        else if (!string.IsNullOrWhiteSpace(resultado.Mensaje))
        {
            ModelState.AddModelError(string.Empty, resultado.Mensaje);
        }

        var datosActuales = await solicitudesAlta.ObtenerDatosFormularioProfesionalAsync(cancelacion);
        CargarDatosEnModelo(modelo, datosActuales);
        return View(nameof(Profesional), modelo);
    }

    [HttpGet(RutaGracias)]
    public IActionResult Gracias()
    {
        var enviada = TempData["SolicitudAltaEnviada"] as bool? == true;
        ViewData["SolicitudRecibida"] = enviada;
        ViewData["TipoSolicitud"] = TempData["SolicitudAltaTipo"] as string ?? "Profesional";
        return View();
    }

    private static void CargarDatosEnModelo(
        SolicitudProfesionalViewModel modelo,
        DatosFormularioProfesionalResponse datos)
    {
        modelo.AreasLogisticas = datos.AreasLogisticas;
        modelo.Ubicaciones = datos.Ubicaciones;
        modelo.RangosExperiencia = datos.RangosExperiencia;
        modelo.TerminosVersion = datos.TerminosVersion ?? 0;
        modelo.PrivacidadVersion = datos.PrivacidadVersion ?? 0;
        modelo.DocumentosLegalesDisponibles = datos.DocumentosLegalesDisponibles;
        modelo.TieneCatalogosProvisionales = datos.TieneCatalogosProvisionales;
    }
}
