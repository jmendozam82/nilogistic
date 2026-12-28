namespace Nilogistic.DTO.Solicitudes;

/// <summary>Error de validación asociado a un campo específico del formulario.</summary>
public sealed record ErrorCampoDto(string Campo, string Mensaje);
