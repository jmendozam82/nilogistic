using Microsoft.Extensions.Logging;
using Nilogistic.BLL.Interfaces;

namespace Nilogistic.BLL.Tareas;

/// <summary>
/// Tarea diaria que limpia borradores vencidos (&gt; 30 días sin actividad) mediante la función
/// acotada <c>app.limpiar_borradores_expirados</c> (HU-071 E5, DB-1).
/// </summary>
public sealed class TareaLimpiarBorradores(
    IServicioBorradores borradores,
    ILogger<TareaLimpiarBorradores> registro) : ITareaProgramada
{
    public string Nombre => "limpiar_borradores";

    public async Task EjecutarAsync(CancellationToken cancelacion)
    {
        var eliminados = await borradores.LimpiarExpiradosAsync(cancelacion);
        registro.LogInformation(
            "Limpieza programada de borradores completada: {Eliminados} registros expirados eliminados.",
            eliminados);
    }
}
