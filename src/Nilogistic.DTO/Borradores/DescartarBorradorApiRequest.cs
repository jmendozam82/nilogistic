namespace Nilogistic.DTO.Borradores;

/// <summary>Cuerpo JSON recibido por <c>POST /api/v1/borradores/{clave}/descartar</c> (HU-071).</summary>
public sealed record DescartarBorradorApiRequest(Guid? EntidadId);
