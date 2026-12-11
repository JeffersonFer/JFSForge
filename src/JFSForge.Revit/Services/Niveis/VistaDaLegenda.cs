using Autodesk.Revit.DB;
using JFSForge.Core.Niveis;

namespace JFSForge.Revit.Services.Niveis
{
    /// <summary>Como está a legenda no projeto: a vista achada, ou o que o usuário precisa fazer.</summary>
    /// <param name="Nome">O nome da vista achada (pode ter sido renomeada) ou o nome configurado.</param>
    internal sealed record SituacaoDaLegenda(View? Vista, string Nome, string? Problema)
    {
        public bool Existe => Vista != null;
    }

    /// <summary>
    /// Acha a legenda em que a ferramenta desenha. A ferramenta NÃO cria vistas: o usuário cria uma legenda vazia com o
    /// nome configurado, e enquanto ela não existir nada é aplicado (é o mais seguro: nunca desenha numa vista errada).
    /// Depois de achada, ela é guardada pelo UniqueId, então renomeá-la no projeto não perde o vínculo.
    /// </summary>
    internal static class VistaDaLegenda
    {
        public static SituacaoDaLegenda Encontrar(Document doc, ConfiguracaoDaLegenda config, LegendaDesenhada guardada)
        {
            var nome = config.NomeEmUso;

            var mesmoNome = string.Equals(guardada.NomeConfigurado, nome, StringComparison.CurrentCultureIgnoreCase);
            if (mesmoNome && guardada.IdUnicoDaVista != null && doc.GetElement(guardada.IdUnicoDaVista) is View salva && EhLegenda(salva))
                return new SituacaoDaLegenda(salva, salva.Name, null);

            var comONome = new FilteredElementCollector(doc)
                .OfClass(typeof(View))
                .Cast<View>()
                .Where(vista => !vista.IsTemplate && string.Equals(vista.Name.Trim(), nome, StringComparison.CurrentCultureIgnoreCase))
                .ToList();

            var legenda = comONome.FirstOrDefault(EhLegenda);
            if (legenda != null)
                return new SituacaoDaLegenda(legenda, legenda.Name, null);

            var problema = comONome.Count > 0
                ? $"A vista \"{nome}\" existe, mas não é uma legenda. Crie uma legenda (Vista › Legendas › Legenda) com esse nome, ou mude o nome na seção Legenda."
                : $"Crie no projeto uma legenda vazia chamada \"{nome}\" (Vista › Legendas › Legenda) e clique em Reler modelo. A ferramenta só desenha numa legenda que já existe.";
            return new SituacaoDaLegenda(null, nome, problema);
        }

        private static bool EhLegenda(View vista) => !vista.IsTemplate && vista.ViewType == ViewType.Legend;
    }
}
