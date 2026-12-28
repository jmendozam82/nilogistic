namespace Nilogistic.DTO.Borradores;

/// <summary>Respuesta de BLL y API al guardar automáticamente un borrador (HU-071).</summary>
public sealed record ResultadoGuardarBorradorResponse(
    EstadoGuardadoBorrador Estado,
    Guid? BorradorId,
    string? ClaveFormulario,
    Guid? EntidadId,
    string? VersionBase,
    DateTime? ActualizadoUtc,
    DateTime? ExpiraUtc,
    string? Mensaje);
