namespace Nilogistic.DTO.Catalogos;

/// <summary>Valor activo de un catálogo maestro expuesto por la BLL.</summary>
public sealed record CatalogoValorResponse(
    Guid Id,
    string CatalogoClave,
    Guid? PadreId,
    string Nombre,
    int Orden,
    bool Provisional);
