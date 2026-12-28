namespace Nilogistic.Utility.Borradores;

/// <summary>Claves cerradas de formularios largos habilitados para guardado automático (HU-071).</summary>
public static class ClavesFormularioBorrador
{
    public const string Post = "post";
    public const string Newsletter = "newsletter";
    public const string Evento = "evento";
    public const string DemoBorrador = "demo-borrador";

    public static string Normalizar(string? clave) =>
        clave?.Trim().ToLowerInvariant() ?? string.Empty;

    public static bool EsPermitida(string? clave, bool permitirDemo = true)
    {
        var normalizada = Normalizar(clave);
        return normalizada switch
        {
            Post or Newsletter or Evento => true,
            DemoBorrador => permitirDemo,
            _ => false
        };
    }
}
