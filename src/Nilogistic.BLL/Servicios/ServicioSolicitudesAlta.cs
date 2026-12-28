using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentValidation;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nilogistic.BLL.Interfaces;
using Nilogistic.DAL.Interfaces.Catalogos;
using Nilogistic.DAL.Interfaces.Solicitudes;
using Nilogistic.DTO.Catalogos;
using Nilogistic.DTO.Correos;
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
/// Orquesta la recepción de solicitudes de alta de Cliente-Profesional (HU-025, FT-020):
/// valida entrada y catálogos de HU-039a, verifica aceptación legal vigente de HU-032,
/// persiste en estado <c>Pendiente</c> con auditoría <c>solicitud_enviada</c> y encola
/// <c>solicitud_recibida</c> + <c>nueva_solicitud</c> (HU-010 / HU-063).
/// </summary>
public sealed class ServicioSolicitudesAlta(
    IRepositorioSolicitudesAlta repositorioSolicitudes,
    IRepositorioCatalogos repositorioCatalogos,
    IServicioDocumentosLegales documentosLegales,
    IServicioDestinatariosAviso destinatariosAviso,
    IServicioPlantillasCorreo plantillas,
    IValidator<CrearSolicitudProfesionalRequest> validadorProfesional,
    IContextoAuditoria contexto,
    IRelojUtc reloj,
    IOptions<OpcionesCorreo> opcionesCorreo,
    ILogger<ServicioSolicitudesAlta> logger) : IServicioSolicitudesAlta
{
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
        var areas = await repositorioCatalogos.ListarValoresActivosAsync(ClavesCatalogo.AreasLogisticas, cancelacion);
        var ubicaciones = await repositorioCatalogos.ListarValoresActivosAsync(ClavesCatalogo.Ubicaciones, cancelacion);
        var terminos = await documentosLegales.ObtenerVigenteAsync(TiposDocumentoLegal.Terminos, cancelacion);
        var privacidad = await documentosLegales.ObtenerVigenteAsync(TiposDocumentoLegal.Privacidad, cancelacion);

        var areasDto = MapearCatalogo(ClavesCatalogo.AreasLogisticas, areas);
        var ubicacionesDto = MapearCatalogo(ClavesCatalogo.Ubicaciones, ubicaciones);
        var provisionales = areasDto.Any(a => a.Provisional) || ubicacionesDto.Any(u => u.Provisional);

        return new DatosFormularioProfesionalResponse(
            areasDto,
            ubicacionesDto,
            RangosExperienciaProfesional.Todos,
            terminos?.Id,
            terminos?.Version,
            privacidad?.Id,
            privacidad?.Version,
            terminos is not null && privacidad is not null,
            provisionales);
    }

    public async Task<ResultadoSolicitudAltaResponse> CrearSolicitudProfesionalAsync(
        CrearSolicitudProfesionalRequest solicitud,
        CancellationToken cancelacion = default)
    {
        var errores = new List<ErrorCampoDto>();
        var validacion = await validadorProfesional.ValidateAsync(solicitud, cancelacion);
        foreach (var fallo in validacion.Errors)
        {
            AgregarErrorUnico(errores, fallo.PropertyName, fallo.ErrorMessage);
        }

        if (solicitud.AreaLogisticaId is { } areaId &&
            areaId != Guid.Empty &&
            !await repositorioCatalogos.ExisteValorActivoAsync(ClavesCatalogo.AreasLogisticas, areaId, cancelacion))
        {
            AgregarErrorUnico(
                errores,
                nameof(CrearSolicitudProfesionalRequest.AreaLogisticaId),
                "El área logística seleccionada no es válida o ya no está activa.");
        }

        if (solicitud.DepartamentoId is { } deptoId &&
            deptoId != Guid.Empty &&
            !await repositorioCatalogos.ExisteValorActivoAsync(ClavesCatalogo.Ubicaciones, deptoId, cancelacion))
        {
            AgregarErrorUnico(
                errores,
                nameof(CrearSolicitudProfesionalRequest.DepartamentoId),
                "La ubicación seleccionada no es válida o ya no está activa.");
        }

        if (errores.Count > 0)
        {
            if (!solicitud.AceptaTerminosYPrivacidad)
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

        if (!solicitud.AceptaTerminosYPrivacidad)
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

        if (solicitud.TerminosVersion != terminos.Version || solicitud.PrivacidadVersion != privacidad.Version)
        {
            logger.LogInformation(
                "Solicitud de alta rechazada por version legal obsoleta. Terminos {MT}/{VT}, Privacidad {MP}/{VP}.",
                solicitud.TerminosVersion,
                terminos.Version,
                solicitud.PrivacidadVersion,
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
        var solicitudId = Guid.NewGuid();
        var entidad = new SolicitudAlta
        {
            Id = solicitudId,
            Tipo = TiposSolicitudAlta.Profesional,
            Estado = EstadosSolicitudAlta.Pendiente,
            Nombres = NormalizarLineaSimple(solicitud.Nombres),
            Apellidos = NormalizarLineaSimple(solicitud.Apellidos),
            Correo = solicitud.Correo!.Trim(),
            Telefono = NormalizarLineaSimple(solicitud.Telefono),
            PaisId = solicitud.PaisId,
            DepartamentoId = solicitud.DepartamentoId,
            AreaLogisticaId = solicitud.AreaLogisticaId!.Value,
            AnosExperienciaRango = solicitud.AnosExperienciaRango!.Trim(),
            LinkedinUrl = NormalizarOpcional(solicitud.LinkedinUrl, multilinea: false),
            Mensaje = NormalizarOpcional(solicitud.Mensaje, multilinea: true),
            TerminosId = terminos.Id,
            PrivacidadId = privacidad.Id,
            AceptadoUtc = ahora,
            IpAceptacion = ip,
            Activo = true
        };

        var userAgentHash = HashUserAgent(contexto.UserAgent);
        var aceptaciones = new AceptacionLegal[]
        {
            new()
            {
                Id = Guid.NewGuid(),
                DocumentoLegalId = terminos.Id,
                Contexto = ContextosAceptacionLegal.SolicitudAlta,
                ReferenciaId = solicitudId,
                AceptadoUtc = ahora,
                Ip = ip,
                UserAgentHash = userAgentHash
            },
            new()
            {
                Id = Guid.NewGuid(),
                DocumentoLegalId = privacidad.Id,
                Contexto = ContextosAceptacionLegal.SolicitudAlta,
                ReferenciaId = solicitudId,
                AceptadoUtc = ahora,
                Ip = ip,
                UserAgentHash = userAgentHash
            }
        };

        var asiento = CrearAsientoSolicitudEnviada(entidad, terminos.Version, privacidad.Version, ahora, ip);
        await repositorioSolicitudes.CrearAsync(entidad, aceptaciones, asiento, cancelacion);

        await EncolarNotificacionesAsync(entidad, ahora, cancelacion);

        return new ResultadoSolicitudAltaResponse(
            EstadoRegistroSolicitud.Creada,
            solicitudId,
            MensajeSolicitudCreada,
            [],
            terminos.Version,
            privacidad.Version);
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
        System.Net.IPAddress ip) => new()
    {
        OcurrioUtc = ahora,
        Tipo = "gestion",
        UsuarioId = contexto.UsuarioId,
        Rol = contexto.Rol,
        Accion = "solicitud_enviada",
        Entidad = "app.solicitudes_alta",
        EntidadId = solicitud.Id.ToString(),
        Antes = null,
        Despues = JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["tipo"] = solicitud.Tipo,
            ["estado"] = solicitud.Estado,
            ["area_logistica_id"] = solicitud.AreaLogisticaId,
            ["departamento_id"] = solicitud.DepartamentoId,
            ["terminos_version"] = terminosVersion,
            ["privacidad_version"] = privacidadVersion
        }),
        Ip = ip,
        UserAgent = contexto.UserAgent,
        CorrelacionId = contexto.CorrelacionId,
        Detalle = null
    };

    private async Task EncolarNotificacionesAsync(
        SolicitudAlta solicitud,
        DateTime ahora,
        CancellationToken cancelacion)
    {
        var urlBase = opcionesCorreo.Value.UrlBaseSitio.TrimEnd('/');
        var nombreCompleto = $"{solicitud.Nombres} {solicitud.Apellidos}".Trim();

        var varsRecibida = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["url_base"] = urlBase,
            ["nombre"] = solicitud.Nombres ?? nombreCompleto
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
            ["nombre_solicitante"] = nombreCompleto,
            ["empresa"] = EtiquetaEmpresaProfesional,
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
