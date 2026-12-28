namespace Nilogistic.DTO.Borradores;

/// <summary>Solicitud de guardado automático de borrador hacia la BLL (HU-071).</summary>
public sealed record GuardarBorradorRequest(
    Guid UsuarioId,
    string ClaveFormulario,
    Guid? EntidadId,
    string Contenido,
    string? VersionBase);
