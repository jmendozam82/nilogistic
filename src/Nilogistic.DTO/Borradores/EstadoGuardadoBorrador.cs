namespace Nilogistic.DTO.Borradores;

/// <summary>Resultado tipado al guardar automáticamente un borrador (HU-071).</summary>
public enum EstadoGuardadoBorrador
{
    Guardado = 0,
    Invalido = 1,
    TamanoExcedido = 2
}
