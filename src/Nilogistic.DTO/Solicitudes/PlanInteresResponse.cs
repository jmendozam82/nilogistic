namespace Nilogistic.DTO.Solicitudes;

/// <summary>Plan de membresía disponible como plan de interés informativo en el alta de Empresa (HU-026).</summary>
public sealed record PlanInteresResponse(
    Guid Id,
    string Nombre,
    string? Descripcion,
    int Orden,
    bool Provisional);
