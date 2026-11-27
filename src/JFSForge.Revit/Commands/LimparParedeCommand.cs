using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Existentes;
using JFSForge.Revit.Application;
using JFSForge.Revit.Services.PrimeiraFiada;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// Limpar parede: apaga TODOS os blocos das paredes selecionadas (todas as fiadas), para corrigir o projeto e relançar.
    /// Dono do bloco = geométrico (D6), entre as selecionadas e as vizinhas: blocos das vizinhas (inclusive as quinas
    /// que elas fazem) ficam. Blocos de outros pavimentos ficam de fora pela altura da parede. Um Ctrl+Z desfaz.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    internal class LimparParedeCommand : IExternalCommand
    {
        private const string Titulo = "Limpar parede";

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            if (!ControleExpiracao.EstaValido())
            {
                TaskDialog.Show("JFS Forge - Versão Expirada", ControleExpiracao.ObterMensagemExpiracao());
                return Result.Failed;
            }

            var documentoDaInterface = commandData.Application.ActiveUIDocument;
            var documento = documentoDaInterface.Document;

            var paredesSelecionadas = SelecaoDeParedesEstruturais.Obter(documentoDaInterface, Titulo, "Selecione as paredes que vão ter os blocos apagados");
            if (paredesSelecionadas == null)
                return Result.Cancelled;

            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            var avisos = new List<string>();

            var selecionadas = paredesSelecionadas.Select(parede => LeitorDeParedes.Ler(parede, avisos)).OfType<ParedeLida>().ToList();
            if (selecionadas.Count == 0)
            {
                TaskDialog.Show(Titulo, "Nenhuma das paredes selecionadas pôde ser lida.\n\n" + string.Join("\n", avisos));
                return Result.Cancelled;
            }

            var vizinhas = LeitorDeParedes.BuscarVizinhas(documento, selecionadas, configuracao.Tolerancias)
                .Select(parede => LeitorDeParedes.Ler(parede, avisos))
                .OfType<ParedeLida>();
            var eixosPorId = selecionadas.Concat(vizinhas).ToDictionary(parede => parede.Eixo.Id, parede => parede.Eixo);

            var blocos = LeitorDeBlocosExistentes.LerTodasAsFiadas(documento, selecionadas, configuracao.Tolerancias.MargemDeVizinhasCm);
            var blocosPorParede = BlocoExistente.PorParede(blocos, eixosPorId, configuracao.Tolerancias);

            var idsSelecionados = selecionadas.Select(parede => parede.Eixo.Id).ToHashSet();
            var blocosParaApagar = blocosPorParede.Where(item => idsSelecionados.Contains(item.Key)).ToList();
            var quantidade = blocosParaApagar.Sum(item => item.Value.Count);

            if (quantidade == 0)
            {
                TaskDialog.Show(Titulo, "As paredes selecionadas não têm blocos.");
                return Result.Cancelled;
            }

            var detalhe = string.Join("\n", blocosParaApagar.OrderBy(item => item.Key).Select(item => $"Parede {item.Key}: {item.Value.Count} bloco(s)"));
            var confirmacao = new TaskDialog(Titulo)
            {
                MainInstruction = $"Apagar {quantidade} bloco(s) de {blocosParaApagar.Count} parede(s)?",
                MainContent = "Todas as fiadas dessas paredes. Os blocos das vizinhas (inclusive as quinas que elas fazem) ficam.\n" +
                              "Para desfazer: Ctrl+Z.",
                ExpandedContent = detalhe,
                CommonButtons = TaskDialogCommonButtons.Yes | TaskDialogCommonButtons.No,
                DefaultButton = TaskDialogResult.No,
            };
            if (confirmacao.Show() != TaskDialogResult.Yes)
                return Result.Cancelled;

            using (var transacao = new Transaction(documento, "Limpar parede"))
            {
                transacao.Start();
                documento.Delete(blocosParaApagar.SelectMany(item => item.Value)
                                                 .Select(bloco => new ElementId(long.Parse(bloco.Identificador)))
                                                 .ToList());
                MarcadorDeParedesForaDoModulo.Desmarcar(documento.ActiveView, selecionadas);
                transacao.Commit();
            }

            TaskDialog.Show(Titulo, $"{quantidade} bloco(s) apagado(s).");
            return Result.Succeeded;
        }
    }
}
