using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using JFSForge.Revit.Application;
using JFSForge.Revit.Domain.SelectionFilters;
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
                    var escolhidas = EscolherTodas(documentoDaInterface, cores);
                    fiadas = escolhidas.Count == 0 ? null : PerguntarFiadas($"{escolhidas.Count} parede(s) escolhida(s), processadas na ordem dos cliques.");
                    if (fiadas != null)
                        foreach (var parede in escolhidas)
                            resultados.Add(ProcessarEPintar(documentoDaInterface, parede, configuracao, fiadas.Value, cores));
                }
                else
                {
                    fiadas = PerguntarFiadas("Cada parede clicada é processada na hora. Esc termina.");
                    if (fiadas != null)
                        while (Clicar(documentoDaInterface, $"Edição ({Descricao(fiadas.Value)}): clique a próxima parede — Esc termina") is { } parede)
                            resultados.Add(ProcessarEPintar(documentoDaInterface, parede, configuracao, fiadas.Value, cores));
                }

                if (fiadas == null || resultados.Count == 0)
                {
                    grupo.RollBack();
                    return Result.Cancelled;
                }

                RestaurarCores(documento, cores, resultados, fiadas.Value);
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

        /// <summary>Fluxo "selecionar tudo antes": cliques até o Esc, cada parede fica azul. Clicar de novo a mesma não repete.</summary>
        private static List<Wall> EscolherTodas(UIDocument documentoDaInterface, CoresDaEdicao cores)
        {
            var escolhidas = new List<Wall>();
            while (Clicar(documentoDaInterface, $"Edição: clique as paredes na ordem em que devem ser feitas ({escolhidas.Count} até agora) — Esc termina") is { } parede)
            {
                if (escolhidas.Any(escolhida => escolhida.Id == parede.Id))
                    continue;

                escolhidas.Add(parede);
                Pintar(documentoDaInterface, "Edição: marcar parede", () => cores.MarcarComoPendente(parede));
            }

            return escolhidas;
        }

        private static ResultadoDaEdicaoDaParede ProcessarEPintar(UIDocument documentoDaInterface, Wall parede, ConfiguracaoPrimeiraFiada configuracao,
                                                                  FiadasDaEdicao fiadas, CoresDaEdicao cores)
        {
            var resultado = EdicaoDeParede.Processar(documentoDaInterface.Document, parede, configuracao, fiadas);
            if (resultado.Erro == null)
                Pintar(documentoDaInterface, "Edição: parede pronta", () => cores.MarcarComoProcessada(parede));
            return resultado;
        }

        /// <summary>Uma parede estrutural clicada, ou null no Esc.</summary>
        private static Wall? Clicar(UIDocument documentoDaInterface, string pedido)
        {
            try
            {
                var referencia = documentoDaInterface.Selection.PickObject(ObjectType.Element, new ParedeEstruturalFilter(), pedido);
                return documentoDaInterface.Document.GetElement(referencia) as Wall;
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                return null;
            }
        }

        private static void Pintar(UIDocument documentoDaInterface, string nome, Action pintura)
        {
            using (var transacao = new Transaction(documentoDaInterface.Document, nome))
            {
                transacao.Start();
                pintura();
                transacao.Commit();
            }

            documentoDaInterface.RefreshActiveView();
        }

        /// <summary>
        /// Cores de antes de volta; fora do módulo = vermelho. Quando a 1ª foi refeita, a parede que agora fecha perde o nosso
        /// vermelho; com a 2ª sozinha, não (pode estar vermelha pela 1ª).
        /// </summary>
        private static void RestaurarCores(Document documento, CoresDaEdicao cores, List<ResultadoDaEdicaoDaParede> resultados, FiadasDaEdicao fiadas)
        {
            var foraDoModulo = resultados.Where(resultado => resultado.ForaDoModulo).Select(resultado => resultado.Parede.Id).ToHashSet();
            var refeitas = resultados.Where(resultado => resultado.Erro == null).Select(resultado => resultado.Parede.Id).ToHashSet();

            using var transacao = new Transaction(documento, "Edição: cores");
            transacao.Start();
            cores.Restaurar(foraDoModulo, id => fiadas != FiadasDaEdicao.Segunda && refeitas.Contains(id));
            transacao.Commit();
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

            var linhas = resultados.Select((resultado, indice) => $"{indice + 1}. Parede {resultado.ParedeId}: {DescricaoDaParede(resultado, fiadas)}");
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

        private static string DescricaoDaParede(ResultadoDaEdicaoDaParede resultado, FiadasDaEdicao fiadas)
        {
            var partes = new List<string>();
            if (fiadas != FiadasDaEdicao.Segunda && (resultado.BlocosNaPrimeira > 0 || resultado.Erro == null))
                partes.Add($"1ª {resultado.BlocosNaPrimeira} blocos{DescricaoDasJuntas(resultado.JuntasVariaveisNaPrimeira)}");
            if (fiadas != FiadasDaEdicao.Primeira && resultado.Erro == null)
                partes.Add($"2ª {resultado.BlocosNaSegunda} blocos{DescricaoDasJuntas(resultado.JuntasVariaveisNaSegunda)}");
            if (resultado.Erro != null)
                partes.Add("⚠ " + resultado.Erro);
            partes.AddRange(resultado.Avisos);
            return string.Join("; ", partes);
        }

        private static string DescricaoDasJuntas(List<TrechoComJuntaVariavel> trechos)
        {
            if (trechos.Count == 0)
                return "";
            var juntas = trechos.Select(trecho => trecho.JuntaRealCm).ToList();
            return $" (juntas variáveis de {juntas.Min():0.##} a {juntas.Max():0.##} cm)";
        }
    }
}
