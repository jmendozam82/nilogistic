using System.Text;
using FluentValidation;
using Nilogistic.BLL.Interfaces;
using Nilogistic.DAL.Interfaces.Borradores;
using Nilogistic.DTO.Borradores;
using Nilogistic.Entity.Borradores;
using Nilogistic.Utility.Borradores;
using Nilogistic.Utility.Contratos;

namespace Nilogistic.BLL.Servicios;

/// <summary>
/// Gestión de borradores automáticos de formularios largos (HU-071, RNF-USA-05).
/// Garantiza aislamiento por usuario (<c>E4</c>), límite de 1 MB (<c>E6</c>), detección de conflicto
/// por versión base (<c>E3</c>) y limpieza por descarte o vencimiento a 30 días (<c>E5</c>), sin
/// generar registros de auditoría.
/// </summary>
public sealed class ServicioBorradores(
    IRepositorioBorradores repositorio,
    IValidator<GuardarBorradorRequest> validador,
    IRelojUtc reloj) : IServicioBorradores
{
    public async Task<ResultadoGuardarBorradorResponse> GuardarAsync(
        GuardarBorradorRequest solicitud,
        CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var claveNormalizada = ClavesFormularioBorrador.Normalizar(solicitud.ClaveFormulario);
        var versionBase = string.IsNullOrWhiteSpace(solicitud.VersionBase)
            ? null
            : solicitud.VersionBase.Trim();

        var normalizada = solicitud with
        {
            ClaveFormulario = claveNormalizada,
            VersionBase = versionBase
        };

        var validacion = await validador.ValidateAsync(normalizada, cancelacion);
        if (!validacion.IsValid)
        {
            return new ResultadoGuardarBorradorResponse(
                EstadoGuardadoBorrador.Invalido,
                null,
                claveNormalizada,
                normalizada.EntidadId,
                versionBase,
                null,
                null,
                validacion.Errors[0].ErrorMessage);
        }

        if (Encoding.UTF8.GetByteCount(normalizada.Contenido) > ConstantesBorradores.TamanoMaximoBytes)
        {
            return new ResultadoGuardarBorradorResponse(
                EstadoGuardadoBorrador.TamanoExcedido,
                null,
                claveNormalizada,
                normalizada.EntidadId,
                versionBase,
                null,
                null,
                ConstantesBorradores.MensajeTamanoExcedido);
        }

        var ahoraUtc = reloj.AhoraUtc;
        var expiraUtc = ahoraUtc.AddDays(ConstantesBorradores.DiasRetencion);

        var borrador = new Borrador
        {
            UsuarioId = normalizada.UsuarioId,
            ClaveFormulario = claveNormalizada,
            EntidadId = normalizada.EntidadId,
            Contenido = normalizada.Contenido,
            VersionBase = versionBase,
            ActualizadoUtc = ahoraUtc,
            ExpiraUtc = expiraUtc
        };

        var guardado = await repositorio.GuardarAsync(borrador, cancelacion);

        return new ResultadoGuardarBorradorResponse(
            EstadoGuardadoBorrador.Guardado,
            guardado.Id,
            guardado.ClaveFormulario,
            guardado.EntidadId,
            guardado.VersionBase,
            guardado.ActualizadoUtc,
            guardado.ExpiraUtc,
            "Borrador guardado");
    }

    public async Task<BorradorResponse?> ObtenerAsync(
        Guid usuarioId,
        string claveFormulario,
        Guid? entidadId = null,
        string? versionActual = null,
        CancellationToken cancelacion = default)
    {
        if (usuarioId == Guid.Empty || !ClavesFormularioBorrador.EsPermitida(claveFormulario))
        {
            return null;
        }

        var normalizada = ClavesFormularioBorrador.Normalizar(claveFormulario);
        var borrador = await repositorio.ObtenerAsync(usuarioId, normalizada, entidadId, cancelacion);
        if (borrador is null || borrador.ExpiraUtc <= reloj.AhoraUtc)
        {
            return null;
        }

        var versionActualNormalizada = string.IsNullOrWhiteSpace(versionActual)
            ? null
            : versionActual.Trim();

        var tieneConflicto = versionActualNormalizada is not null
            && !string.IsNullOrWhiteSpace(borrador.VersionBase)
            && !string.Equals(borrador.VersionBase, versionActualNormalizada, StringComparison.Ordinal);

        return new BorradorResponse(
            borrador.Id,
            borrador.ClaveFormulario,
            borrador.EntidadId,
            borrador.Contenido,
            borrador.VersionBase,
            borrador.ActualizadoUtc,
            borrador.ExpiraUtc,
            tieneConflicto,
            versionActualNormalizada);
    }

    public Task<bool> DescartarAsync(
        Guid usuarioId,
        string claveFormulario,
        Guid? entidadId = null,
        CancellationToken cancelacion = default)
    {
        if (usuarioId == Guid.Empty || !ClavesFormularioBorrador.EsPermitida(claveFormulario))
        {
            return Task.FromResult(false);
        }

        return repositorio.DescartarAsync(
            usuarioId,
            ClavesFormularioBorrador.Normalizar(claveFormulario),
            entidadId,
            cancelacion);
    }

    public Task<int> LimpiarExpiradosAsync(CancellationToken cancelacion = default) =>
        repositorio.LimpiarExpiradosAsync(reloj.AhoraUtc, cancelacion);
}
