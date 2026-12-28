using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nilogistic.BLL.Interfaces;
using Nilogistic.DAL.Interfaces.Catalogos;
using Nilogistic.DAL.Interfaces.Solicitudes;
using Nilogistic.DTO.Catalogos;
using Nilogistic.DTO.Correos;
using Nilogistic.DTO.Legal;
using Nilogistic.DTO.Solicitudes;
using Nilogistic.Entity.Auditoria;
using Nilogistic.Entity.Legal;
using Nilogistic.Entity.Solicitudes;
using Nilogistic.Utility.Avisos;
using Nilogistic.Utility.Catalogos;
using Nilogistic.Utility.Configuracion;
using Nilogistic.Utility.Contratos;
using Nilogistic.Utility.Legal;
using Nilogistic.Utility.Utilidades;

namespace Nilogistic.BLL.Servicios;

/// <summary>
/// Orquesta la recepción de solicitudes de alta de Cliente-Profesional (HU-025) y
/// Cliente-Empresa (HU-026, FT-020): valida entrada y catálogos de HU-039a, verifica aceptación
/// legal vigente de HU-032, persiste en estado <c>Pendiente</c> con auditoría
/// <c>solicitud_enviada</c> y encola <c>solicitud_recibida</c> + <c>nueva_solicitud</c>.
/// </summary>
public sealed class ServicioSolicitudesAlta(
    IRepositorioSolicitudesAlta repositorioSolicitudes,
    IRepositorioCatalogos repositorioCatalogos,
    IServicioDocumentosLegales documentosLegales,
    IServicioDestinatariosAviso destinatariosAviso,
    IServicioPlantillasCorreo plantillas,
    IValidator<CrearSolicitudProfesionalRequest> validadorProfesional,
    IValidator<CrearSolicitudEmpresaRequest> validadorEmpresa,
    IContextoAuditoria contexto,
    IRelojUtc reloj,
    IOptions<OpcionesCorreo> opcionesCorreo,
    ILogger<ServicioSolicitudesAlta> logger) : IServicioSolicitudesAlta
{
    private const string TipoClienteEmpresa = "empresa";
    private const string PlantillaSolicitudRecibida = "solicitud_recibida";
    private const string PlantillaNuevaSolicitud = "nueva_solicitud";
    private const string EtiquetaEmpresaProfesional = "Profesional independiente";

    private const string MensajeCamposInvalidos = "Revisa los campos marcados antes de enviar tu solicitud.";
    private const string MensajeConsentimientoRequerido =
        "Debes aceptar los Términos y condiciones y la Política de privacidad para enviar tu solicitud.";
    private const string MensajeVersionLegalObsoleta =
        "Los textos legales cambiaron mientras completabas el formulario. Revísalos nuevamente antes de enviar.";
    private const string MensajeSinDocumentosLegales =
        "El registro no está disponible temporalmente porque aún no hay textos legales vigentes.";
    private const string MensajeIpRequerida =
        "No pudimos validar tu dirección de origen para registrar la aceptación legal.";
    private const string MensajeSolicitudCreada =
        "Recibimos tu solicitud de alta. Revisa tu correo para conocer los siguientes pasos.";

    public async Task<DatosFormularioProfesionalResponse> ObtenerDatosFormularioProfesionalAsync(
        CancellationToken cancelacion = default)
    {
        var baseDatos = await CargarBaseFormularioAsync(cancelacion);
        return new DatosFormularioProfesionalResponse(
            baseDatos.Areas,
            baseDatos.Ubicaciones,
            RangosExperienciaProfesional.Todos,
            baseDatos.Terminos?.Id,
            baseDatos.Terminos?.Version,
            baseDatos.Privacidad?.Id,
            baseDatos.Privacidad?.Version,
            baseDatos.Terminos is not null && baseDatos.Privacidad is not null,
            baseDatos.TieneProvisionales);
    }

    public async Task<DatosFormularioEmpresaResponse> ObtenerDatosFormularioEmpresaAsync(
        CancellationToken cancelacion = default)
    {
        var baseDatos = await CargarBaseFormularioAsync(cancelacion);
        var planes = await repositorioCatalogos.ListarPlanesActivosAsync(TipoClienteEmpresa, cancelacion);
        var planesDto = planes
            .Select(p => new PlanInteresResponse(p.Id, p.Nombre, p.Descripcion, p.Orden, p.Provisional))
            .ToArray();

        return new DatosFormularioEmpresaResponse(
            baseDatos.Areas,
            baseDatos.Ubicaciones,
            planesDto,
            baseDatos.Terminos?.Id,
            baseDatos.Terminos?.Version,
            baseDatos.Privacidad?.Id,
            baseDatos.Privacidad?.Version,
            baseDatos.Terminos is not null && baseDatos.Privacidad is not null,
            baseDatos.TieneProvisionales || planesDto.Any(p => p.Provisional));
    }

    public async Task<ResultadoSolicitudAltaResponse> CrearSolicitudProfesionalAsync(
        CrearSolicitudProfesionalRequest solicitud,
        CancellationToken cancelacion = default)
    {
        var validacion = await validadorProfesional.ValidateAsync(solicitud, cancelacion);
        var errores = MapearErrores(validacion);

        await ValidarCatalogosAsync(errores, solicitud.AreaLogisticaId, solicitud.DepartamentoId, cancelacion);

        if (errores.Count > 0)
        {
            return RespuestaValidacionFallida(errores, solicitud.AceptaTerminosYPrivacidad);
        }

        var nombres = NormalizarLineaSimple(solicitud.Nombres);
        var apellidos = NormalizarLineaSimple(solicitud.Apellidos);
        var nombreCompleto = $"{nombres} {apellidos}".Trim();

        var entidad = new SolicitudAlta
        {
            Id = Guid.NewGuid(),
            Tipo = TiposSolicitudAlta.Profesional,
            Estado = EstadosSolicitudAlta.Pendiente,
            Nombres = nombres,
            Apellidos = apellidos,
            Correo = solicitud.Correo!.Trim(),
            Telefono = NormalizarLineaSimple(solicitud.Telefono),
            PaisId = solicitud.PaisId,
            DepartamentoId = solicitud.DepartamentoId,
            AreaLogisticaId = solicitud.AreaLogisticaId!.Value,
            AnosExperienciaRango = solicitud.AnosExperienciaRango!.Trim(),
            LinkedinUrl = NormalizarOpcional(solicitud.LinkedinUrl, multilinea: false),
            Mensaje = NormalizarOpcional(solicitud.Mensaje, multilinea: true),
            Activo = true
        };

        return await PersistirYNotificarAsync(
            entidad,
            solicitud.AceptaTerminosYPrivacidad,
            solicitud.TerminosVersion,
            solicitud.PrivacidadVersion,
            string.IsNullOrEmpty(nombres) ? nombreCompleto : nombres,
            nombreCompleto,
            EtiquetaEmpresaProfesional,
            cancelacion);
    }

    public async Task<ResultadoSolicitudAltaResponse> CrearSolicitudEmpresaAsync(
        CrearSolicitudEmpresaRequest solicitud,
        CancellationToken cancelacion = default)
    {
        var validacion = await validadorEmpresa.ValidateAsync(solicitud, cancelacion);
        var errores = MapearErrores(validacion);

        await ValidarCatalogosAsync(errores, solicitud.AreaLogisticaId, solicitud.DepartamentoId, cancelacion);
        var planCanonico = await ResolverPlanEmpresaAsync(errores, solicitud.PlanInteres, cancelacion);

        if (errores.Count > 0)
        {
            return RespuestaValidacionFallida(errores, solicitud.AceptaTerminosYPrivacidad);
        }

        var razonSocial = NormalizarLineaSimple(solicitud.RazonSocial);
        var nombreComercial = NormalizarLineaSimple(solicitud.NombreComercial);
        var contactoNombre = NormalizarLineaSimple(solicitud.ContactoNombre);

        var entidad = new SolicitudAlta
        {
            Id = Guid.NewGuid(),
            Tipo = TiposSolicitudAlta.Empresa,
            Estado = EstadosSolicitudAlta.Pendiente,
            RazonSocial = razonSocial,
            NombreComercial = nombreComercial,
            Ruc = solicitud.Ruc!.Trim().ToUpperInvariant(),
            RucVerificado = false,
            ContactoNombre = contactoNombre,
            ContactoCargo = NormalizarLineaSimple(solicitud.ContactoCargo),
            Correo = solicitud.Correo!.Trim(),
            Telefono = NormalizarLineaSimple(solicitud.Telefono),
            DepartamentoId = solicitud.DepartamentoId,
            AreaLogisticaId = solicitud.AreaLogisticaId!.Value,
            SitioWeb = NormalizarOpcional(solicitud.SitioWeb, multilinea: false),
            PlanInteres = planCanonico,
            Mensaje = NormalizarOpcional(solicitud.Mensaje, multilinea: true),
            Activo = true
        };

        var etiquetaEmpresa = string.Equals(nombreComercial, razonSocial, StringComparison.OrdinalIgnoreCase)
            ? nombreComercial
            : $"{nombreComercial} ({razonSocial})";

        return await PersistirYNotificarAsync(
            entidad,
            solicitud.AceptaTerminosYPrivacidad,
            solicitud.TerminosVersion,
            solicitud.PrivacidadVersion,
            contactoNombre,
            contactoNombre,
            etiquetaEmpresa,
            cancelacion);
    }

    private async Task<(
        IReadOnlyList<CatalogoValorResponse> Areas,
        IReadOnlyList<CatalogoValorResponse> Ubicaciones,
        DocumentoLegalResponse? Terminos,
        DocumentoLegalResponse? Privacidad,
        bool TieneProvisionales)> CargarBaseFormularioAsync(CancellationToken cancelacion)
    {
        var areas = await repositorioCatalogos.ListarValoresActivosAsync(ClavesCatalogo.AreasLogisticas, cancelacion);
        var ubicaciones = await repositorioCatalogos.ListarValoresActivosAsync(ClavesCatalogo.Ubicaciones, cancelacion);
        var terminos = await documentosLegales.ObtenerVigenteAsync(TiposDocumentoLegal.Terminos, cancelacion);
        var privacidad = await documentosLegales.ObtenerVigenteAsync(TiposDocumentoLegal.Privacidad, cancelacion);

        var areasDto = MapearCatalogo(ClavesCatalogo.AreasLogisticas, areas);
        var ubicacionesDto = MapearCatalogo(ClavesCatalogo.Ubicaciones, ubicaciones);
        var provisionales = areasDto.Any(a => a.Provisional) || ubicacionesDto.Any(u => u.Provisional);

        return (areasDto, ubicacionesDto, terminos, privacidad, provisionales);
    }

    private async Task ValidarCatalogosAsync(
        List<ErrorCampoDto> errores,
        Guid? areaLogisticaId,
        Guid? departamentoId,
        CancellationToken cancelacion)
    {
        if (areaLogisticaId is { } areaId &&
            areaId != Guid.Empty &&
            !await repositorioCatalogos.ExisteValorActivoAsync(ClavesCatalogo.AreasLogisticas, areaId, cancelacion))
        {
            AgregarErrorUnico(
                errores,
                nameof(CrearSolicitudProfesionalRequest.AreaLogisticaId),
                "El área logística seleccionada no es válida o ya no está activa.");
        }

        if (departamentoId is { } deptoId &&
            deptoId != Guid.Empty &&
            !await repositorioCatalogos.ExisteValorActivoAsync(ClavesCatalogo.Ubicaciones, deptoId, cancelacion))
        {
            AgregarErrorUnico(
                errores,
                nameof(CrearSolicitudProfesionalRequest.DepartamentoId),
                "La ubicación seleccionada no es válida o ya no está activa.");
        }
    }

    private async Task<string?> ResolverPlanEmpresaAsync(
        List<ErrorCampoDto> errores,
        string? planInteres,
        CancellationToken cancelacion)
    {
        if (string.IsNullOrWhiteSpace(planInteres))
        {
            return null;
        }

        var limpio = planInteres.Trim();
        var planes = await repositorioCatalogos.ListarPlanesActivosAsync(TipoClienteEmpresa, cancelacion);
        var encontrado = planes.FirstOrDefault(p =>
            string.Equals(p.Nombre, limpio, StringComparison.OrdinalIgnoreCase));

        if (encontrado is null)
        {
            AgregarErrorUnico(
                errores,
                nameof(CrearSolicitudEmpresaRequest.PlanInteres),
                "El plan de interés seleccionado no es válido o no está activo.");
            return null;
        }

        return encontrado.Nombre;
    }

    private async Task<ResultadoSolicitudAltaResponse> PersistirYNotificarAsync(
        SolicitudAlta entidad,
        bool aceptaTerminosYPrivacidad,
        int terminosVersion,
        int privacidadVersion,
        string nombreParaRecibida,
        string nombreSolicitanteAdmin,
        string etiquetaEmpresaAdmin,
        CancellationToken cancelacion)
    {
        if (!aceptaTerminosYPrivacidad)
        {
            return new ResultadoSolicitudAltaResponse(
                EstadoRegistroSolicitud.ConsentimientoRequerido,
                null,
                MensajeConsentimientoRequerido,
                [new ErrorCampoDto(nameof(CrearSolicitudProfesionalRequest.AceptaTerminosYPrivacidad), MensajeConsentimientoRequerido)]);
        }

        var ip = contexto.Ip;
        if (ip is null)
        {
            logger.LogWarning("Solicitud de alta rechazada: no se pudo determinar la IP de origen.");
            return new ResultadoSolicitudAltaResponse(
                EstadoRegistroSolicitud.ValidacionFallida,
                null,
                MensajeIpRequerida,
                [new ErrorCampoDto(string.Empty, MensajeIpRequerida)]);
        }

        var terminos = await documentosLegales.ObtenerVigenteAsync(TiposDocumentoLegal.Terminos, cancelacion);
        var privacidad = await documentosLegales.ObtenerVigenteAsync(TiposDocumentoLegal.Privacidad, cancelacion);
        if (terminos is null || privacidad is null)
        {
            logger.LogWarning("Solicitud de alta bloqueada: faltan versiones legales vigentes de terminos o privacidad.");
            return new ResultadoSolicitudAltaResponse(
                EstadoRegistroSolicitud.SinDocumentosLegales,
                null,
                MensajeSinDocumentosLegales,
                []);
        }

        if (terminosVersion != terminos.Version || privacidadVersion != privacidad.Version)
        {
            logger.LogInformation(
                "Solicitud de alta rechazada por version legal obsoleta. Terminos {MT}/{VT}, Privacidad {MP}/{VP}.",
                terminosVersion,
                terminos.Version,
                privacidadVersion,
                privacidad.Version);

            return new ResultadoSolicitudAltaResponse(
                EstadoRegistroSolicitud.VersionLegalObsoleta,
                null,
                MensajeVersionLegalObsoleta,
                [new ErrorCampoDto(nameof(CrearSolicitudProfesionalRequest.AceptaTerminosYPrivacidad), MensajeVersionLegalObsoleta)],
                terminos.Version,
                privacidad.Version);
        }

        var ahora = reloj.AhoraUtc;
        entidad.TerminosId = terminos.Id;
        entidad.PrivacidadId = privacidad.Id;
        entidad.AceptadoUtc = ahora;
        entidad.IpAceptacion = ip;

        var userAgentHash = HashUserAgent(contexto.UserAgent);
        var aceptaciones = new AceptacionLegal[]
        {
            new()
            {
                Id = Guid.NewGuid(),
                DocumentoLegalId = terminos.Id,
                Contexto = ContextosAceptacionLegal.SolicitudAlta,
                ReferenciaId = entidad.Id,
                AceptadoUtc = ahora,
                Ip = ip,
                UserAgentHash = userAgentHash
            },
            new()
            {
                Id = Guid.NewGuid(),
                DocumentoLegalId = privacidad.Id,
                Contexto = ContextosAceptacionLegal.SolicitudAlta,
                ReferenciaId = entidad.Id,
                AceptadoUtc = ahora,
                Ip = ip,
                UserAgentHash = userAgentHash
            }
        };

        var asiento = CrearAsientoSolicitudEnviada(entidad, terminos.Version, privacidad.Version, ahora, ip);
        await repositorioSolicitudes.CrearAsync(entidad, aceptaciones, asiento, cancelacion);

        await EncolarNotificacionesAsync(
            entidad,
            ahora,
            nombreParaRecibida,
            nombreSolicitanteAdmin,
            etiquetaEmpresaAdmin,
            cancelacion);

        return new ResultadoSolicitudAltaResponse(
            EstadoRegistroSolicitud.Creada,
            entidad.Id,
            MensajeSolicitudCreada,
            [],
            terminos.Version,
            privacidad.Version);
    }

    private static List<ErrorCampoDto> MapearErrores(ValidationResult validacion)
    {
        var errores = new List<ErrorCampoDto>();
        foreach (var fallo in validacion.Errors)
        {
            AgregarErrorUnico(errores, fallo.PropertyName, fallo.ErrorMessage);
        }
        return errores;
    }

    private static ResultadoSolicitudAltaResponse RespuestaValidacionFallida(
        List<ErrorCampoDto> errores,
        bool aceptaTerminosYPrivacidad)
    {
        if (!aceptaTerminosYPrivacidad)
        {
            AgregarErrorUnico(
                errores,
                nameof(CrearSolicitudProfesionalRequest.AceptaTerminosYPrivacidad),
                MensajeConsentimientoRequerido);
        }

        return new ResultadoSolicitudAltaResponse(
            EstadoRegistroSolicitud.ValidacionFallida,
            null,
            MensajeCamposInvalidos,
            errores);
    }

    private static IReadOnlyList<CatalogoValorResponse> MapearCatalogo(
        string clave,
        IReadOnlyList<Nilogistic.Entity.Catalogos.CatalogoValor> valores) =>
        valores
            .Select(v => new CatalogoValorResponse(v.Id, clave, v.PadreId, v.Nombre, v.Orden, v.Provisional))
            .ToArray();

    private static void AgregarErrorUnico(List<ErrorCampoDto> errores, string campo, string mensaje)
    {
        if (!errores.Any(e => string.Equals(e.Campo, campo, StringComparison.Ordinal) &&
                              string.Equals(e.Mensaje, mensaje, StringComparison.Ordinal)))
        {
            errores.Add(new ErrorCampoDto(campo, mensaje));
        }
    }

    private static string NormalizarLineaSimple(string? valor) =>
        string.IsNullOrWhiteSpace(valor)
            ? string.Empty
            : new string(valor.Trim().Where(c => !char.IsControl(c)).ToArray());

    private static string? NormalizarOpcional(string? valor, bool multilinea)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return null;
        }

        var filtrado = new string(valor.Trim()
            .Where(c => !char.IsControl(c) || (multilinea && (c == '\r' || c == '\n')))
            .ToArray());

        return string.IsNullOrWhiteSpace(filtrado) ? null : filtrado;
    }

    private static string? HashUserAgent(string? userAgent)
    {
        if (string.IsNullOrEmpty(userAgent))
        {
            return null;
        }

        var bytes = Encoding.UTF8.GetBytes(userAgent);
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }

    private RegistroAuditoria CrearAsientoSolicitudEnviada(
        SolicitudAlta solicitud,
        int terminosVersion,
        int privacidadVersion,
        DateTime ahora,
        IPAddress ip)
    {
        var datosDespues = new Dictionary<string, object?>
        {
            ["tipo"] = solicitud.Tipo,
            ["estado"] = solicitud.Estado,
            ["area_logistica_id"] = solicitud.AreaLogisticaId,
            ["departamento_id"] = solicitud.DepartamentoId,
            ["terminos_version"] = terminosVersion,
            ["privacidad_version"] = privacidadVersion
        };

        if (string.Equals(solicitud.Tipo, TiposSolicitudAlta.Empresa, StringComparison.Ordinal))
        {
            datosDespues["ruc_verificado"] = solicitud.RucVerificado;
            datosDespues["plan_interes"] = solicitud.PlanInteres;
        }

        return new RegistroAuditoria
        {
            OcurrioUtc = ahora,
            Tipo = "gestion",
            UsuarioId = contexto.UsuarioId,
            Rol = contexto.Rol,
            Accion = "solicitud_enviada",
            Entidad = "app.solicitudes_alta",
            EntidadId = solicitud.Id.ToString(),
            Antes = null,
            Despues = JsonSerializer.Serialize(datosDespues),
            Ip = ip,
            UserAgent = contexto.UserAgent,
            CorrelacionId = contexto.CorrelacionId,
            Detalle = null
        };
    }

    private async Task EncolarNotificacionesAsync(
        SolicitudAlta solicitud,
        DateTime ahora,
        string nombreParaRecibida,
        string nombreSolicitanteAdmin,
        string etiquetaEmpresaAdmin,
        CancellationToken cancelacion)
    {
        var urlBase = opcionesCorreo.Value.UrlBaseSitio.TrimEnd('/');

        var varsRecibida = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["url_base"] = urlBase,
            ["nombre"] = nombreParaRecibida
        };

        var resRecibida = await plantillas.EncolarAsync(
            new SolicitudPlantilla(
                PlantillaSolicitudRecibida,
                solicitud.Correo,
                null,
                $"solicitud_recibida:{solicitud.Id:N}",
                varsRecibida),
            cancelacion);

        if (resRecibida.Estado == EstadoEncolado.Rechazado)
        {
            logger.LogWarning(
                "No se pudo encolar solicitud_recibida para {SolicitudId}: {Motivo}.",
                solicitud.Id,
                resRecibida.Motivo);
        }

        var destinatarios = await destinatariosAviso.ObtenerActivosAsync(
            ListasAviso.NuevasSolicitudes,
            cancelacion);

        if (destinatarios.Count == 0)
        {
            logger.LogWarning(
                "Lista de destinatarios {Lista} vacia al recibir solicitud {SolicitudId} (HU-063).",
                ListasAviso.NuevasSolicitudes,
                solicitud.Id);
            return;
        }

        var varsAviso = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["url_base"] = urlBase,
            ["nombre_solicitante"] = nombreSolicitanteAdmin,
            ["empresa"] = etiquetaEmpresaAdmin,
            ["fecha_hora"] = FechaNicaragua.Formatear(ahora),
            ["enlace_revision"] = $"{urlBase}/admin/solicitudes/{solicitud.Id}"
        };

        foreach (var destinatario in destinatarios)
        {
            var huellaDestinatario = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(destinatario.Correo.Trim().ToLowerInvariant())))[..16]
                .ToLowerInvariant();
            var resAviso = await plantillas.EncolarAsync(
                new SolicitudPlantilla(
                    PlantillaNuevaSolicitud,
                    destinatario.Correo,
                    null,
                    $"nueva_solicitud:{solicitud.Id:N}:{huellaDestinatario}",
                    varsAviso),
                cancelacion);

            if (resAviso.Estado == EstadoEncolado.Rechazado)
            {
                logger.LogWarning(
                    "No se pudo encolar nueva_solicitud para {SolicitudId}: {Motivo}.",
                    solicitud.Id,
                    resAviso.Motivo);
            }
        }
    }
}
