using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Revit.Application;
using JFSForge.Revit.Services.PrimeiraFiada;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// Edição (D20): refaz a 1ª, a 2ª ou a 1ª + 2ª fiada parede por parede, na ordem dos cliques — cada parede pronta vira
    /// restrição para a próxima (D5). Paredes com blocos são refeitas sem perguntar. Azul = escolhida, verde = pronta; no fim
    /// as cores voltam e as fora do módulo ficam vermelhas. Tudo num grupo de transações: um Ctrl+Z desfaz.
    /// Dois fluxos (Configurações › Fiada › Edição): selecionar tudo antes, ou processar a cada clique.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    internal class EdicaoCommand : IExternalCommand
    {
        private const string Titulo = "Edição";

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            if (!ControleExpiracao.EstaValido())
            {
                TaskDialog.Show("JFS Forge - Versão Expirada", ControleExpiracao.ObterMensagemExpiracao());
                return Result.Failed;
            }

            var documentoDaInterface = commandData.Application.ActiveUIDocument;
            var documento = documentoDaInterface.Document;
            var configuracaoCarregada = RepositorioDeConfiguracao.Carregar(documento);
            var configuracao = configuracaoCarregada.Configuracao;
            var fluxo = configuracao.Edicao.Fluxo;

            // A seleção atual atrapalharia a leitura das cores; a ordem vem só dos cliques.
            documentoDaInterface.Selection.SetElementIds(new List<ElementId>());

            using var grupo = new TransactionGroup(documento, "Edição de fiadas");
            grupo.Start();
            var cores = new CoresDaEdicao(documento, documento.ActiveView);
            var resultados = new List<ResultadoDaEdicaoDaParede>();
            FiadasDaEdicao? fiadas;

            try
            {
                if (fluxo == FluxoDaEdicao.SelecionarTudoAntes)
                {
                    var escolhidas = ParedesEmSequencia.EscolherEmOrdem(documentoDaInterface, cores, Titulo);
                    fiadas = escolhidas.Count == 0 ? null : PerguntarFiadas($"{escolhidas.Count} parede(s) escolhida(s), processadas na ordem dos cliques.");
                    if (fiadas != null)
                        foreach (var parede in escolhidas)
                            resultados.Add(ParedesEmSequencia.ProcessarEPintar(documentoDaInterface, parede, configuracao, fiadas.Value, cores));
                }
                else
                {
                    fiadas = PerguntarFiadas("Cada parede clicada é processada na hora. Esc termina.");
                    if (fiadas != null)
                        while (ParedesEmSequencia.Clicar(documentoDaInterface, $"Edição ({Descricao(fiadas.Value)}): clique a próxima parede — Esc termina") is { } parede)
                            resultados.Add(ParedesEmSequencia.ProcessarEPintar(documentoDaInterface, parede, configuracao, fiadas.Value, cores));
                }

                if (fiadas == null || resultados.Count == 0)
                {
                    grupo.RollBack();
                    return Result.Cancelled;
                }

                ParedesEmSequencia.RestaurarCores(documento, cores, resultados, primeiraFoiRefeita: fiadas != FiadasDaEdicao.Segunda);
                grupo.Assimilate();
            }
            catch (Exception erro)
            {
                if (grupo.HasStarted())
                    grupo.RollBack();
                TaskDialog.Show(Titulo, $"A edição foi desfeita por um erro inesperado:\n{erro.Message}");
                return Result.Failed;
            }

            MostrarResumo(resultados, fiadas.Value, cores, configuracaoCarregada.Avisos);
            return Result.Succeeded;
        }

        private static FiadasDaEdicao? PerguntarFiadas(string explicacao)
        {
            var janela = new TaskDialog(Titulo)
            {
                MainInstruction = "Que fiadas refazer?",
                MainContent = explicacao + "\n\nOs blocos que a parede já tem nessas fiadas são apagados e lançados de novo. Os encontros seguem os blocos das vizinhas, inclusive as que acabaram de ser feitas.",
                CommonButtons = TaskDialogCommonButtons.Cancel,
            };
            janela.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "1ª fiada");
            janela.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, "2ª fiada", "Sobre a 1ª que já está no modelo.");
            janela.AddCommandLink(TaskDialogCommandLinkId.CommandLink3, "1ª + 2ª fiada");

            return janela.Show() switch
            {
                TaskDialogResult.CommandLink1 => FiadasDaEdicao.Primeira,
                TaskDialogResult.CommandLink2 => FiadasDaEdicao.Segunda,
                TaskDialogResult.CommandLink3 => FiadasDaEdicao.PrimeiraESegunda,
                _ => null,
            };
        }

        private static string Descricao(FiadasDaEdicao fiadas) => fiadas switch
        {
            FiadasDaEdicao.Primeira => "1ª fiada",
            FiadasDaEdicao.Segunda => "2ª fiada",
            _ => "1ª + 2ª fiada",
        };

        private static void MostrarResumo(List<ResultadoDaEdicaoDaParede> resultados, FiadasDaEdicao fiadas, CoresDaEdicao cores, IEnumerable<string> avisosDaConfiguracao)
        {
            var feitas = resultados.Count(resultado => resultado.Erro == null);
            var foraDoModulo = resultados.Count(resultado => resultado.ForaDoModulo);
            var comErro = resultados.Count - feitas;

            var texto = $"Fiadas: {Descricao(fiadas)}\nParedes processadas: {feitas} de {resultados.Count}";
            if (fiadas != FiadasDaEdicao.Segunda)
                texto += $"\nBlocos na 1ª fiada: {resultados.Sum(resultado => resultado.BlocosNaPrimeira)}";
            if (fiadas != FiadasDaEdicao.Primeira)
                texto += $"\nBlocos na 2ª fiada: {resultados.Sum(resultado => resultado.BlocosNaSegunda)}";
            if (foraDoModulo > 0)
                texto += cores.VistaAceitaCores
                    ? $"\n\n{foraDoModulo} parede(s) com juntas variáveis, pintadas de vermelho na vista \"{cores.NomeDaVista}\"."
                    : $"\n\n{foraDoModulo} parede(s) com juntas variáveis (a vista \"{cores.NomeDaVista}\" não aceita cores).";
            if (comErro > 0)
                texto += $"\n{comErro} parede(s) com problema — ver detalhes.";
            texto += "\n\nPara desfazer tudo: Ctrl+Z (uma vez).";

            var linhas = resultados.Select((resultado, indice) => $"{indice + 1}. Parede {resultado.ParedeId}: {ParedesEmSequencia.DescricaoDaParede(resultado, fiadas)}");
            var detalhes = string.Join("\n", linhas);
            var avisos = avisosDaConfiguracao.ToList();
            if (avisos.Count > 0)
                detalhes += "\n\nCONFIGURAÇÃO\n" + string.Join("\n", avisos);

            var janela = new TaskDialog(Titulo)
            {
                MainInstruction = comErro == 0 ? "Edição concluída" : "Edição concluída com problemas",
                MainContent = texto,
                ExpandedContent = detalhes,
            };
            janela.Show();
        }
    }
}
