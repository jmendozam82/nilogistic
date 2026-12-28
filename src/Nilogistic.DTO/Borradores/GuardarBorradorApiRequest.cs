using System.Text.Json;

namespace Nilogistic.DTO.Borradores;

/// <summary>Cuerpo JSON recibido por <c>PUT /api/v1/borradores/{clave}</c> (HU-071).</summary>
public sealed record GuardarBorradorApiRequest(
    Guid? EntidadId,
    JsonElement Contenido,
    string? VersionBase);
