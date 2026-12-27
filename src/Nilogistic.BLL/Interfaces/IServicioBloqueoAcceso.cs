using System.Net;
using Nilogistic.DTO.Identidad;

namespace Nilogistic.BLL.Interfaces;

public interface IServicioBloqueoAcceso
{
    Task<EstadoOrigenDto> ConsultarOrigenAsync(
        IPAddress? ip,
        CancellationToken cancelacion = default);

    Task<EstadoOrigenDto> RegistrarFalloAsync(
        DatosIntentoAccesoDto? usuario,
        CancellationToken cancelacion = default);

    Task<bool> DesbloquearAsync(Guid usuarioId, CancellationToken cancelacion = default);
}
