namespace Nilogistic.Utility.Borradores;

/// <summary>Límites operativos y mensajes de guardado automático de borradores (HU-071, RNF-USA-05).</summary>
public static class ConstantesBorradores
{
    public const int TamanoMaximoBytes = 1_048_576;
    public const int DiasRetencion = 30;
    public const int LongitudMaximaClave = 80;
    public const int LongitudMaximaVersionBase = 128;

    public const string MensajeTamanoExcedido =
        "El borrador supera el límite de 1 MB y no puede guardarse automáticamente. Guarda el formulario de forma definitiva.";
}
