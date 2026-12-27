namespace Nilogistic.DTO.Identidad;

public enum EstadoOrigen
{
    Normal,
    RequiereDesafio,
    Bloqueado
}

public sealed record EstadoOrigenDto(EstadoOrigen Estado);
