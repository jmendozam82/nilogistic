using Deque.AxeCore.Commons;
using Deque.AxeCore.Playwright;
using FluentAssertions;
using Nilogistic.Pruebas.Base;

namespace Nilogistic.Accesibilidad.Tests;

/// <summary>
/// Verifica WCAG 2.2 AA en las pantallas públicas estáticas de solicitud de alta (<c>/solicitar-alta</c>
/// y <c>/solicitar-alta/gracias</c>) que no requieren base de datos en la CI (HU-025).
/// </summary>
[Collection(NavegadorFixture.Coleccion)]
public class SolicitarAltaAccesibilidadTests(NavegadorFixture navegador)
{
    private static readonly string[] Rutas = ["/solicitar-alta", "/solicitar-alta/gracias"];
    private static readonly string[] Etiquetas = ["wcag2a", "wcag2aa", "wcag21a", "wcag21aa", "wcag22aa"];
    private static readonly (int Ancho, int Alto)[] Viewports = [(1280, 800), (360, 800)];

    [HechoConNavegador]
    [Hu("HU-025", "E1")]
    public async Task Las_pantallas_publicas_de_alta_no_tienen_violaciones_graves()
    {
        var graves = new List<string>();

        foreach (var ruta in Rutas)
        {
            foreach (var (ancho, alto) in Viewports)
            {
                await using var pagina = await navegador.NuevaPaginaAsync(ancho, alto);
                await pagina.IrAAsync(ruta);

                var opciones = new AxeRunOptions
                {
                    RunOnly = new RunOnlyOptions { Type = "tag", Values = Etiquetas.ToList() }
                };
                var resultado = await pagina.Pagina.RunAxe(opciones);

                foreach (var violacion in resultado.Violations)
                {
                    if (string.Equals(violacion.Impact, "serious", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(violacion.Impact, "critical", StringComparison.OrdinalIgnoreCase))
                    {
                        graves.Add($"{ruta} · {ancho}px · {violacion.Id} · {violacion.Nodes.Count()} nodo(s)");
                    }
                }
            }
        }

        graves.Should().BeEmpty("axe no debe encontrar violaciones graves ni críticas:\n{0}", string.Join("\n", graves));
    }
}
