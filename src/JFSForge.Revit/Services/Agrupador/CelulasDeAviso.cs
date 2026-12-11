using Autodesk.Revit.DB;
using JFSForge.Revit.Services.PrimeiraFiada;
using JFSForge.UI.Windows.Colmeia;

namespace JFSForge.Revit.Services.Agrupador
{
    /// <summary>
    /// Leva os avisos das paredes para uma colmeia (o editor de grupos ou a colmeia só de avisos): entra a célula do aviso
    /// novo, sai a do resolvido, e a do que mudou de motivo é refeita. Guarda a elevação de cada célula para o duplo clique.
    /// </summary>
    internal static class CelulasDeAviso
    {
        public const string Prefixo = "aviso-";

        /// <returns>Quantos avisos ficaram na colmeia.</returns>
        public static int Sincronizar(JanelaDaColmeia janela, Dictionary<string, ElementId> elevacaoDaCelula, Document documento)
        {
            var avisos = AvisosDasParedes.Do(documento);
            var ids = avisos.Select(a => a.IdDaCelula).ToHashSet();
            foreach (var id in elevacaoDaCelula.Keys.Where(id => id.StartsWith(Prefixo, StringComparison.Ordinal) && !ids.Contains(id)).ToList())
            {
                janela.Remover(id);
                elevacaoDaCelula.Remove(id);
            }
            foreach (var aviso in avisos)
            {
                if (janela.Tem(aviso.IdDaCelula))
                    janela.Remover(aviso.IdDaCelula, animar: false); // o motivo pode ter mudado
                janela.Adicionar(aviso.Celula());
                elevacaoDaCelula[aviso.IdDaCelula] = aviso.Elevacao ?? ElementId.InvalidElementId;
            }
            return avisos.Count;
        }
    }
}
