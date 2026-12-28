namespace Nilogistic.Entity.Borradores;

/// <summary>
/// Borrador automático de un formulario largo en <c>app.borradores</c> (HU-071, Fase 5 B §4).
/// No hereda <c>EntidadBase</c>: los borradores no se auditan y se limpian por descarte o vencimiento
/// mediante funciones <c>SECURITY DEFINER</c> (DB-1).
/// </summary>
public sealed class Borrador
{
    public Guid Id { get; set; }

    public Guid UsuarioId { get; set; }

    public string ClaveFormulario { get; set; } = string.Empty;

    public Guid? EntidadId { get; set; }

    public string Contenido { get; set; } = "{}";

    public string? VersionBase { get; set; }

    public DateTime ActualizadoUtc { get; set; }

    public DateTime ExpiraUtc { get; set; }
}
