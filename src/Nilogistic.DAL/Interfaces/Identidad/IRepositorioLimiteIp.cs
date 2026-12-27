using Nilogistic.Entity.Identidad;

namespace Nilogistic.DAL.Interfaces.Identidad;

public interface IRepositorioLimiteIp
{
    Task<LimiteIp?> ConsultarAsync(string ipGrupo, CancellationToken cancelacion = default);

    Task<LimiteIp> RegistrarFalloAsync(
        string ipGrupo,
        DateTime ahoraUtc,
        TimeSpan ventana,
        CancellationToken cancelacion = default);

    Task<bool> AplicarEstadoAsync(
        string ipGrupo,
        DateTime ahoraUtc,
        bool desafioRequerido,
        DateTime? bloqueoHastaUtc,
        bool soloSiNoBloqueado,
        CancellationToken cancelacion = default);
}
