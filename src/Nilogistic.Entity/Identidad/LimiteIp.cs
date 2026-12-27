namespace Nilogistic.Entity.Identidad;

public sealed class LimiteIp
{
    public string IpGrupo { get; set; } = string.Empty;

    public DateTime VentanaInicioUtc { get; set; }

    public int Fallidos { get; set; }

    public bool DesafioRequerido { get; set; }

    public DateTime? BloqueoHastaUtc { get; set; }
}
