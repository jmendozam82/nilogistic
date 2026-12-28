namespace Nilogistic.Aplicacion.Models.Panel;

/// <summary>Configuración del bloque reutilizable de guardado automático de borradores (HU-071).</summary>
public sealed class BorradorAutomaticoViewModel
{
    public string ClaveFormulario { get; init; } = string.Empty;

    public Guid? EntidadId { get; init; }

    public string? VersionActual { get; init; }

    public string UsuarioIdentificador { get; init; } = string.Empty;

    public string RutaRetorno { get; init; } = string.Empty;

    public int DebounceMilisegundos { get; init; } = 3000;

    public int IntervaloMaximoMilisegundos { get; init; } = 30000;
}
