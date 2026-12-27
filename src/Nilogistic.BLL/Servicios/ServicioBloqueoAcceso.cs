using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nilogistic.BLL.Interfaces;
using Nilogistic.BLL.Parametros;
using Nilogistic.DAL.Interfaces;
using Nilogistic.DAL.Interfaces.Identidad;
using Nilogistic.DTO.Correos;
using Nilogistic.DTO.Identidad;
using Nilogistic.Entity.Auditoria;
using Nilogistic.Utility.Configuracion;
using Nilogistic.Utility.Contratos;
using Nilogistic.Utility.Seguridad;
using Nilogistic.Utility.Utilidades;

namespace Nilogistic.BLL.Servicios;

public sealed class ServicioBloqueoAcceso(
    IRepositorioLimiteIp limiteIp,
    IRepositorioUsuarios usuarios,
    IServicioParametros parametros,
    IServicioPlantillasCorreo plantillas,
    IContextoAuditoria contexto,
    IRelojUtc reloj,
    IOptions<OpcionesCorreo> opcionesCorreo,
    ILogger<ServicioBloqueoAcceso> logger) : IServicioBloqueoAcceso
{
    private const string PlantillaBloqueo = "cuenta_bloqueada";
    private const string DispositivoNoIdentificado = "Acceso web";
    private const string UbicacionNoDeterminada = "No determinada";

    public async Task<EstadoOrigenDto> ConsultarOrigenAsync(
        IPAddress? ip,
        CancellationToken cancelacion = default)
    {
        var ahora = reloj.AhoraUtc;
        var ventana = await parametros.ObtenerDuracionAsync(
            ClavesParametro.BloqueoCuentaVentanaMin, cancelacion);
        var fila = await limiteIp.ConsultarAsync(ClienteIp.GrupoCidr(ip), cancelacion);

        if (fila is null)
        {
            return new EstadoOrigenDto(EstadoOrigen.Normal);
        }

        if (fila.BloqueoHastaUtc is { } fin && fin > ahora)
        {
            return new EstadoOrigenDto(EstadoOrigen.Bloqueado);
        }

        if (fila.DesafioRequerido && fila.VentanaInicioUtc > ahora - ventana)
        {
            return new EstadoOrigenDto(EstadoOrigen.RequiereDesafio);
        }

        return new EstadoOrigenDto(EstadoOrigen.Normal);
    }

    public async Task<EstadoOrigenDto> RegistrarFalloAsync(
        DatosIntentoAccesoDto? usuario,
        CancellationToken cancelacion = default)
    {
        var ahora = reloj.AhoraUtc;
        var ventana = await parametros.ObtenerDuracionAsync(
            ClavesParametro.BloqueoCuentaVentanaMin, cancelacion);
        var intentosCuenta = Math.Min(
            await parametros.ObtenerEnteroAsync(ClavesParametro.BloqueoCuentaIntentos, cancelacion),
            LimitesNoRelajables.Obtener(ClavesParametro.BloqueoCuentaIntentos).Maximo ?? 10);
        var duracionCuenta = await parametros.ObtenerDuracionAsync(
            ClavesParametro.BloqueoCuentaDuracionMin, cancelacion);
        var desafioIp = await parametros.ObtenerEnteroAsync(
            ClavesParametro.BloqueoIpDesafioIntentos, cancelacion);
        var bloqueoIp = await parametros.ObtenerEnteroAsync(
            ClavesParametro.BloqueoIpIntentos, cancelacion);
        var duracionIp = await parametros.ObtenerDuracionAsync(
            ClavesParametro.BloqueoIpDuracionMin, cancelacion);

        if (desafioIp >= bloqueoIp)
        {
            throw new InvalidOperationException(ReglasRelacionales.MensajeDesafio);
        }

        var grupoCidr = ClienteIp.GrupoCidr(contexto.Ip);
        var filaIp = await limiteIp.RegistrarFalloAsync(grupoCidr, ahora, ventana, cancelacion);
        var ventanaVigente = filaIp.VentanaInicioUtc > ahora - ventana;
        var bloqueoIpVigente = filaIp.BloqueoHastaUtc is { } finIp && finIp > ahora;
        var requiereDesafio = ventanaVigente && (filaIp.DesafioRequerido || filaIp.Fallidos >= desafioIp);

        if (!bloqueoIpVigente && ventanaVigente && filaIp.Fallidos >= bloqueoIp)
        {
            var aplicado = await limiteIp.AplicarEstadoAsync(
                grupoCidr, ahora, true, ahora.Add(duracionIp), true, cancelacion);
            bloqueoIpVigente = aplicado;
            requiereDesafio = true;
        }
        else if (requiereDesafio && !filaIp.DesafioRequerido && ventanaVigente)
        {
            await limiteIp.AplicarEstadoAsync(grupoCidr, ahora, true, null, false, cancelacion);
        }

        var cuentaAplica = usuario is { Activo: true, CuentaActivadaUtc: not null, BloqueoHabilitado: true };
        var cuentaBloqueadaVigente = usuario?.BloqueoFinUtc is { } finCuenta && finCuenta > ahora;

        if (cuentaAplica && !cuentaBloqueadaVigente)
        {
            var actualizado = await usuarios.IncrementarIntentoFallidoAsync(
                usuario!.UsuarioId, ahora, ventana, cancelacion);

            if (actualizado is not null && actualizado.IntentosFallidos >= intentosCuenta)
            {
                var finBloqueo = ahora.Add(duracionCuenta);
                var minutos = (int)duracionCuenta.TotalMinutes;
                var asiento = CrearAsiento(
                    "cuenta_bloqueada",
                    usuario,
                    grupoCidr,
                    JsonSerializer.Serialize(new { intentos_fallidos = actualizado.IntentosFallidos, bloqueo_fin_utc = (DateTime?)null }),
                    JsonSerializer.Serialize(new { intentos_fallidos = actualizado.IntentosFallidos, bloqueo_fin_utc = finBloqueo }),
                    JsonSerializer.Serialize(new { minutos_bloqueo = minutos, clave_origen = grupoCidr }));

                var bloqueado = await usuarios.FijarBloqueoAsync(
                    usuario.UsuarioId, ahora, finBloqueo, asiento, cancelacion);

                if (bloqueado)
                {
                    await EncolarAvisoAsync(usuario, minutos, ahora, finBloqueo, cancelacion);
                }
            }
        }

        return bloqueoIpVigente
            ? new EstadoOrigenDto(EstadoOrigen.Bloqueado)
            : requiereDesafio
                ? new EstadoOrigenDto(EstadoOrigen.RequiereDesafio)
                : new EstadoOrigenDto(EstadoOrigen.Normal);
    }

    public async Task<bool> DesbloquearAsync(Guid usuarioId, CancellationToken cancelacion = default)
    {
        var ahora = reloj.AhoraUtc;
        var asiento = new RegistroAuditoria
        {
            OcurrioUtc = ahora,
            Tipo = "seguridad",
            UsuarioId = usuarioId,
            Accion = "cuenta_desbloqueada",
            Entidad = "identidad.usuarios",
            EntidadId = usuarioId.ToString(),
            Antes = JsonSerializer.Serialize(new { bloqueo_fin_utc = "vigente-o-sin-bloqueo" }),
            Despues = JsonSerializer.Serialize(new { bloqueo_fin_utc = (DateTime?)null, intentos_fallidos = 0 }),
            Detalle = JsonSerializer.Serialize(new { motivo = "manual" }),
            Ip = ClienteIp.GrupoRed(contexto.Ip),
            CorrelacionId = contexto.CorrelacionId
        };

        return await usuarios.DesbloquearAsync(usuarioId, ahora, asiento, cancelacion);
    }

    private RegistroAuditoria CrearAsiento(
        string accion,
        DatosIntentoAccesoDto usuario,
        string grupoCidr,
        string antes,
        string despues,
        string detalle) => new()
    {
        OcurrioUtc = reloj.AhoraUtc,
        Tipo = "seguridad",
        UsuarioId = usuario.UsuarioId,
        Rol = usuario.TipoCuenta,
        Accion = accion,
        Entidad = "identidad.usuarios",
        EntidadId = usuario.UsuarioId.ToString(),
        Antes = antes,
        Despues = despues,
        Detalle = detalle,
        Ip = ClienteIp.GrupoRed(contexto.Ip),
        CorrelacionId = contexto.CorrelacionId
    };

    private async Task EncolarAvisoAsync(
        DatosIntentoAccesoDto usuario,
        int minutos,
        DateTime ahora,
        DateTime finBloqueo,
        CancellationToken cancelacion)
    {
        var urlBase = opcionesCorreo.Value.UrlBaseSitio.TrimEnd('/');
        var variables = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["url_base"] = urlBase,
            ["nombre"] = usuario.Correo.Split('@')[0],
            ["minutos_bloqueo"] = minutos.ToString(CultureInfo.InvariantCulture),
            ["fecha_hora"] = FechaNicaragua.Formatear(ahora),
            ["dispositivo"] = DispositivoNoIdentificado,
            ["ubicacion_aproximada"] = UbicacionNoDeterminada,
            ["enlace_recuperacion"] = urlBase + "/cuenta/recuperar"
        };

        var clave = $"cuenta_bloqueada:{usuario.UsuarioId:N}:{finBloqueo:yyyyMMddHHmmss}";
        var resultado = await plantillas.EncolarAsync(
            new SolicitudPlantilla(PlantillaBloqueo, usuario.Correo, null, clave, variables),
            cancelacion);

        if (resultado.Estado != EstadoEncolado.Encolado)
        {
            logger.LogWarning(
                "El aviso de bloqueo no se encolo: {Motivo}.",
                resultado.Motivo);
        }
    }
}
