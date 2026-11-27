using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using JFSForge.Revit.Application;
using JFSForge.Revit.Domain;
using JFSForge.Revit.Domain.SelectionFilters;
using JFSForge.Revit.Services.PrimeiraFiada;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// Lançamento da 1ª fiada a partir das paredes (docs/primeira-fiada.md).
    /// Etapa 5a: só lê as paredes, calcula e mostra o relatório — ainda não cria blocos.
    /// </summary>
    [Transaction(TransactionMode.ReadOnly)]
    internal class PrimeiraFiadaCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            if (!ControleExpiracao.EstaValido())
            {
                TaskDialog.Show("JFS Forge - Versão Expirada", ControleExpiracao.ObterMensagemExpiracao());
                return Result.Failed;
            }

            var documentoDaInterface = commandData.Application.ActiveUIDocument;
            var documento = documentoDaInterface.Document;

            var paredesSelecionadas = ParedesSelecionadas(documentoDaInterface);
            if (paredesSelecionadas == null)
                return Result.Cancelled;

            // Etapa 6 trará a configuração gravada; por enquanto, valores de fábrica.
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            var avisosDaLeitura = new List<string>();

            var processadas = paredesSelecionadas
                .Select(parede => LeitorDeParedes.Ler(parede, avisosDaLeitura))
                .OfType<ParedeLida>()
                .ToList();

            if (processadas.Count == 0)
            {
                TaskDialog.Show("1ª Fiada", "Nenhuma das paredes selecionadas pôde ser lida.\n\n" + string.Join("\n", avisosDaLeitura));
                return Result.Cancelled;
            }

            var vizinhas = LeitorDeParedes.BuscarVizinhas(documento, processadas, configuracao.Tolerancias)
                .Select(parede => LeitorDeParedes.Ler(parede, avisosDaLeitura))
                .OfType<ParedeLida>()
                .ToList();

            var plano = PlanejadorComPrevisao.Planejar(
                processadas.Concat(vizinhas).Select(parede => parede.Eixo),
                configuracao,
                paredesProcessadas: new HashSet<string>(processadas.Select(parede => parede.Eixo.Id)));

            MostrarRelatorio(plano, processadas, vizinhas, avisosDaLeitura);
            return Result.Succeeded;
        }

        /// <summary>
        /// Seleção obrigatória (D1): usa as paredes estruturais já selecionadas ou pede para selecionar.
        /// Nunca cai para "todas as paredes". Null = cancelado ou nada selecionado.
        /// </summary>
        private static List<Wall>? ParedesSelecionadas(UIDocument documentoDaInterface)
        {
            var documento = documentoDaInterface.Document;

            var jaSelecionadas = documentoDaInterface.Selection.GetElementIds()
                .Select(documento.GetElement)
                .Where(elemento => elemento != null && RevitElementoIdentificador.IsParedeEstrutural(elemento))
                .Cast<Wall>()
                .ToList();

            if (jaSelecionadas.Count > 0)
                return jaSelecionadas;

            try
            {
                var escolhidas = documentoDaInterface.Selection
                    .PickObjects(ObjectType.Element, new ParedeEstruturalFilter(), "Selecione as paredes estruturais para a 1ª fiada")
                    .Select(referencia => documento.GetElement(referencia))
                    .OfType<Wall>()
                    .ToList();

                if (escolhidas.Count > 0)
                    return escolhidas;
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                // Seleção cancelada: cai no aviso abaixo.
            }

            TaskDialog.Show("1ª Fiada", "Nenhuma parede estrutural selecionada. O comando não fez nada.");
            return null;
        }

        private static void MostrarRelatorio(PlanoDaPrimeiraFiada plano, List<ParedeLida> processadas, List<ParedeLida> vizinhas, List<string> avisosDaLeitura)
        {
            var detalhes = RelatorioDaPrimeiraFiada.Detalhes(plano, processadas, vizinhas, avisosDaLeitura);

            var janela = new TaskDialog("1ª Fiada — diagnóstico")
            {
                MainInstruction = "Cálculo da 1ª fiada (nenhum bloco foi criado)",
                MainContent = RelatorioDaPrimeiraFiada.Resumo(plano, processadas, vizinhas, avisosDaLeitura) +
                              "\n\nBlocos já existentes ainda não são considerados nesta versão.",
                ExpandedContent = detalhes,
                CommonButtons = TaskDialogCommonButtons.Close,
            };
            janela.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Copiar relatório completo");

            if (janela.Show() == TaskDialogResult.CommandLink1)
                System.Windows.Clipboard.SetText(RelatorioDaPrimeiraFiada.Resumo(plano, processadas, vizinhas, avisosDaLeitura) + "\n\n" + detalhes);
        }
    }
}
