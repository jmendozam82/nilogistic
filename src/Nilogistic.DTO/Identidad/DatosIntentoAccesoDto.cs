namespace Nilogistic.DTO.Identidad;

public sealed record DatosIntentoAccesoDto(
    Guid UsuarioId,
    string Correo,
    string TipoCuenta,
    bool Activo,
    DateTime? CuentaActivadaUtc,
    bool BloqueoHabilitado,
    DateTime? BloqueoFinUtc);
