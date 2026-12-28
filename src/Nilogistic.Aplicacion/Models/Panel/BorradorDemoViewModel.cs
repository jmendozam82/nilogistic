namespace Nilogistic.Aplicacion.Models.Panel;

/// <summary>Modelo de la pantalla de demostración de borradores automáticos en Panel (HU-071).</summary>
public sealed class BorradorDemoViewModel
{
    public string Titulo { get; set; } = string.Empty;

    public string Resumen { get; set; } = string.Empty;

    public string Contenido { get; set; } = string.Empty;

    public string VersionActual { get; set; } = "v1";

    public Guid? EntidadId { get; set; }

    public bool GuardadoDefinitivo { get; set; }
}
