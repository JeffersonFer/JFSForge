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
    /// Lê as paredes, calcula, mostra o relatório e, se o usuário pedir, cria os blocos numa única transação (um Ctrl+Z desfaz).
    /// </summary>
    [Transaction(TransactionMode.Manual)]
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

            var escolha = MostrarRelatorio(plano, processadas, vizinhas, avisosDaLeitura);
            if (escolha == EscolhaDoUsuario.SoRelatorio)
                return Result.Succeeded;

            var incluirSegundaFiada = escolha == EscolhaDoUsuario.LancarPrimeiraESegunda;
            ResultadoDoLancamento lancamento;

            using (var transacao = new Transaction(documento, incluirSegundaFiada ? "Lançar 1ª e 2ª fiada (conferência)" : "Lançar 1ª fiada"))
            {
                transacao.Start();
                lancamento = LancadorDeBlocos.Lancar(
                    documento, plano,
                    processadas.ToDictionary(parede => parede.Eixo.Id),
                    configuracao.Catalogo,
                    incluirSegundaFiada);
                transacao.Commit();
            }

            MostrarResultadoDoLancamento(plano, lancamento, incluirSegundaFiada);
            return Result.Succeeded;
        }

        private enum EscolhaDoUsuario
        {
            SoRelatorio,
            LancarPrimeira,
            LancarPrimeiraESegunda,
        }

        private static void MostrarResultadoDoLancamento(PlanoDaPrimeiraFiada plano, ResultadoDoLancamento lancamento, bool incluiuSegundaFiada)
        {
            var linhasIncompletas = plano.Linhas.Count(linha => !linha.PrimeiraFiada.Completa);

            var texto = $"Blocos criados na 1ª fiada: {lancamento.BlocosNaPrimeiraFiada}";
            if (incluiuSegundaFiada)
                texto += $"\nBlocos criados na 2ª fiada (prevista, só para conferência): {lancamento.BlocosNaSegundaFiada}";
            if (linhasIncompletas > 0)
                texto += $"\n\n{linhasIncompletas} linha(s) não fecharam a modulação: lançadas só as partes que fecharam (ver avisos no relatório).";
            if (lancamento.Avisos.Count > 0)
                texto += "\n\n" + string.Join("\n", lancamento.Avisos);
            texto += "\n\nPara desfazer tudo: Ctrl+Z (uma vez).";

            TaskDialog.Show("1ª Fiada", texto);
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

        private static EscolhaDoUsuario MostrarRelatorio(PlanoDaPrimeiraFiada plano, List<ParedeLida> processadas, List<ParedeLida> vizinhas, List<string> avisosDaLeitura)
        {
            var resumo = RelatorioDaPrimeiraFiada.Resumo(plano, processadas, vizinhas, avisosDaLeitura);
            var detalhes = RelatorioDaPrimeiraFiada.Detalhes(plano, processadas, vizinhas, avisosDaLeitura);

            while (true)
            {
                var janela = new TaskDialog("1ª Fiada")
                {
                    MainInstruction = "Cálculo da 1ª fiada",
                    MainContent = resumo +
                                  "\n\nBlocos já existentes ainda não são considerados nesta versão: rode em paredes sem blocos.",
                    ExpandedContent = detalhes,
                    CommonButtons = TaskDialogCommonButtons.Close,
                };
                janela.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Lançar a 1ª fiada");
                janela.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, "Lançar a 1ª fiada e a 2ª prevista",
                    "Só para conferência visual da amarração. A 2ª fiada definitiva virá de um comando próprio.");
                janela.AddCommandLink(TaskDialogCommandLinkId.CommandLink3, "Copiar o relatório completo",
                    "Copia o texto e volta para esta janela.");

                switch (janela.Show())
                {
                    case TaskDialogResult.CommandLink1:
                        return EscolhaDoUsuario.LancarPrimeira;
                    case TaskDialogResult.CommandLink2:
                        return EscolhaDoUsuario.LancarPrimeiraESegunda;
                    case TaskDialogResult.CommandLink3:
                        System.Windows.Clipboard.SetText(resumo + "\n\n" + detalhes);
                        continue;
                    default:
                        return EscolhaDoUsuario.SoRelatorio;
                }
            }
        }
    }
}
