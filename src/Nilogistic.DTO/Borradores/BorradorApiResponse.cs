using System.Text.Json;

namespace Nilogistic.DTO.Borradores;

/// <summary>Borrador devuelto al navegador desde <c>GET /api/v1/borradores/{clave}</c> (HU-071).</summary>
public sealed record BorradorApiResponse(
    Guid Id,
    string ClaveFormulario,
    Guid? EntidadId,
    JsonElement Contenido,
    string? VersionBase,
    DateTime ActualizadoUtc,
    DateTime ExpiraUtc,
    bool TieneConflicto,
    string? VersionActual);
