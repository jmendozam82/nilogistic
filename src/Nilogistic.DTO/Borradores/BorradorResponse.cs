namespace Nilogistic.DTO.Borradores;

/// <summary>Borrador recuperado desde la BLL incluyendo indicador de conflicto (HU-071 E3).</summary>
public sealed record BorradorResponse(
    Guid Id,
    string ClaveFormulario,
    Guid? EntidadId,
    string Contenido,
    string? VersionBase,
    DateTime ActualizadoUtc,
    DateTime ExpiraUtc,
    bool TieneConflicto,
    string? VersionActual);
