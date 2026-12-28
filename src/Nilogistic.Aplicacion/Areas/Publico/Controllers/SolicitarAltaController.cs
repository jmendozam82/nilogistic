using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Nilogistic.Aplicacion.Models.Solicitudes;
using Nilogistic.Aplicacion.Seguridad;
using Nilogistic.BLL.Interfaces;
using Nilogistic.DTO.Solicitudes;

namespace Nilogistic.Aplicacion.Areas.Publico.Controllers;

/// <summary>
/// Flujo público de solicitud de alta (P11, P12, P13 y P14; HU-025 y HU-026).
/// El envío POST protege contra CSRF (filtro global + atributo explícito), anti-bot
/// (<see cref="ValidarAntiBotAttribute"/>) y límite de frecuencia (<c>solicitud-alta</c>: 5/h por IP).
/// </summary>
[Area("Publico")]
[AllowAnonymous]
public sealed class SolicitarAltaController(IServicioSolicitudesAlta solicitudesAlta) : Controller
{
    public const string RutaSeleccion = "/solicitar-alta";
    public const string RutaProfesional = "/solicitar-alta/profesional";
    public const string RutaEmpresa = "/solicitar-alta/empresa";
    public const string RutaGracias = "/solicitar-alta/gracias";

    [HttpGet(RutaSeleccion)]
    public IActionResult Index() => View();

    [HttpGet(RutaProfesional)]
    public async Task<IActionResult> Profesional(CancellationToken cancelacion)
    {
        var datos = await solicitudesAlta.ObtenerDatosFormularioProfesionalAsync(cancelacion);
        var modelo = new SolicitudProfesionalViewModel();
        CargarDatosProfesional(modelo, datos);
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
            return RedirigirAGracias("Profesional");
        }

        RegistrarErroresEnModelState(resultado);
        var datosActuales = await solicitudesAlta.ObtenerDatosFormularioProfesionalAsync(cancelacion);
        CargarDatosProfesional(modelo, datosActuales);
        return View(nameof(Profesional), modelo);
    }

    [HttpGet(RutaEmpresa)]
    public async Task<IActionResult> Empresa(CancellationToken cancelacion)
    {
        var datos = await solicitudesAlta.ObtenerDatosFormularioEmpresaAsync(cancelacion);
        var modelo = new SolicitudEmpresaViewModel();
        CargarDatosEmpresa(modelo, datos);
        return View(modelo);
    }

    [HttpPost(RutaEmpresa)]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(PoliticasLimiteFrecuencia.SolicitudAlta)]
    [ValidarAntiBot]
    public async Task<IActionResult> EnviarEmpresa(
        SolicitudEmpresaViewModel modelo,
        CancellationToken cancelacion)
    {
        var resultado = await solicitudesAlta.CrearSolicitudEmpresaAsync(
            new CrearSolicitudEmpresaRequest(
                modelo.RazonSocial,
                modelo.NombreComercial,
                modelo.Ruc,
                modelo.AreaLogisticaId,
                modelo.DepartamentoId,
                modelo.SitioWeb,
                modelo.PlanInteres,
                modelo.ContactoNombre,
                modelo.ContactoCargo,
                modelo.Correo,
                modelo.Telefono,
                modelo.Mensaje,
                modelo.AceptaTerminosYPrivacidad,
                modelo.TerminosVersion,
                modelo.PrivacidadVersion),
            cancelacion);

        if (resultado.Estado == EstadoRegistroSolicitud.Creada)
        {
            return RedirigirAGracias("Empresa");
        }

        RegistrarErroresEnModelState(resultado);
        var datosActuales = await solicitudesAlta.ObtenerDatosFormularioEmpresaAsync(cancelacion);
        CargarDatosEmpresa(modelo, datosActuales);
        return View(nameof(Empresa), modelo);
    }

    [HttpGet(RutaGracias)]
    public IActionResult Gracias()
    {
        var enviada = TempData["SolicitudAltaEnviada"] as bool? == true;
        ViewData["SolicitudRecibida"] = enviada;
        ViewData["TipoSolicitud"] = TempData["SolicitudAltaTipo"] as string ?? "Profesional";
        return View();
    }

    private RedirectToActionResult RedirigirAGracias(string tipo)
    {
        TempData["SolicitudAltaEnviada"] = true;
        TempData["SolicitudAltaTipo"] = tipo;
        return RedirectToAction(nameof(Gracias));
    }

    private void RegistrarErroresEnModelState(ResultadoSolicitudAltaResponse resultado)
    {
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
    }

    private static void CargarDatosProfesional(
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

    private static void CargarDatosEmpresa(
        SolicitudEmpresaViewModel modelo,
        DatosFormularioEmpresaResponse datos)
    {
        modelo.AreasLogisticas = datos.AreasLogisticas;
        modelo.Ubicaciones = datos.Ubicaciones;
        modelo.PlanesEmpresa = datos.PlanesEmpresa;
        modelo.TerminosVersion = datos.TerminosVersion ?? 0;
        modelo.PrivacidadVersion = datos.PrivacidadVersion ?? 0;
        modelo.DocumentosLegalesDisponibles = datos.DocumentosLegalesDisponibles;
        modelo.TieneCatalogosProvisionales = datos.TieneCatalogosProvisionales;
    }
}
