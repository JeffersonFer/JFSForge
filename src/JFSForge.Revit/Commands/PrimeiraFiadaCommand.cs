using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Existentes;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using JFSForge.Revit.Application;
using JFSForge.Revit.Domain;
using JFSForge.Revit.Domain.SelectionFilters;
using JFSForge.Revit.Services.PrimeiraFiada;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// Lançamento da 1ª fiada a partir das paredes (docs/primeira-fiada.md). Paredes que já têm blocos: pergunta
    /// Processar/Pular (D4) e, ao refazer, apaga só os blocos delas.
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

            var paredesSelecionadas = SelecaoDeParedesEstruturais.Obter(documentoDaInterface, "1ª Fiada", "Selecione as paredes estruturais para a 1ª fiada");
            if (paredesSelecionadas == null)
                return Result.Cancelled;

            // Configuração em uso: a do projeto, ou o meu padrão, ou a de fábrica (D9).
            var configuracaoCarregada = RepositorioDeConfiguracao.Carregar(documento);
            var configuracao = configuracaoCarregada.Configuracao;
            var paredes = ParedesDoComando.Ler(documento, paredesSelecionadas, configuracao, "1ª Fiada");
            if (paredes == null)
                return Result.Cancelled;
            paredes.Avisos.AddRange(configuracaoCarregada.Avisos);

            // Blocos da 1ª fiada já lançados, agrupados pela parede dona (geométrica, D6).
            var primeiraFiada = paredes.BlocosDaFiada(1);

            // D4: parede selecionada que já tem 1ª fiada — perguntar antes de qualquer cálculo. As puladas viram vizinhas
            // (os blocos delas passam a ser restrição, D5).
            var paredesPuladas = PerguntaDeParedeComBlocos.Perguntar(documentoDaInterface, paredes.Processadas, "1ª fiada",
                primeiraFiada.PorParede.ToDictionary(item => item.Key, item => item.Value.Count), out var cancelado);
            if (cancelado)
                return Result.Cancelled;

            paredes.TornarVizinhas(paredesPuladas);
            if (paredes.Processadas.Count == 0)
            {
                TaskDialog.Show("1ª Fiada", "Todas as paredes selecionadas foram puladas. O comando não fez nada.");
                return Result.Cancelled;
            }

            var idsProcessados = paredes.IdsProcessados;
            var paredesRefeitas = idsProcessados.Where(primeiraFiada.PorParede.ContainsKey).ToList();
            if (paredesRefeitas.Count > 0)
                paredes.Avisos.Add($"Parede(s) refeita(s) — a 1ª fiada atual será apagada e lançada de novo: {string.Join(", ", paredesRefeitas)}.");
            if (paredesPuladas.Count > 0)
                paredes.Avisos.Add($"Parede(s) pulada(s) — mantêm os blocos e entram como vizinhas: {string.Join(", ", paredesPuladas)}.");

            var encontrosDecididosPorBlocos = new HashSet<int>();
            IReadOnlySet<string>? DecisaoPelosBlocos(JFSForge.Core.PrimeiraFiada.Nos.No no)
            {
                var quemPassa = DecisaoPorBlocosExistentes.QuemPassa(no, paredes.EixosPorId, primeiraFiada.Todos, idsProcessados, configuracao.Tolerancias);
                if (quemPassa != null)
                    encontrosDecididosPorBlocos.Add(no.Id);
                return quemPassa;
            }

            var plano = PlanejadorComPrevisao.Planejar(
                paredes.EixosPorId.Values,
                configuracao,
                paredesProcessadas: idsProcessados,
                decisoesFixas: DecisaoPelosBlocos);

            var escolha = MostrarRelatorio(plano, paredes.Processadas, paredes.Vizinhas, paredes.Avisos, encontrosDecididosPorBlocos, configuracao.AlturaDaFiadaCm);
            if (escolha == EscolhaDoUsuario.SoRelatorio)
                return Result.Succeeded;

            var incluirSegundaFiada = escolha == EscolhaDoUsuario.LancarPrimeiraESegunda;
            ResultadoDoLancamento lancamento;
            var foraDoModulo = SoParedesProcessadas(plano.JuntasVariaveisPorParede(), paredes.Processadas);
            bool vistaAceitouAMarca;

            // D4: ao refazer, apaga SOMENTE os blocos das paredes processadas — a 1ª fiada sempre; a 2ª (de conferência)
            // só quando ela também vai ser lançada, para não duplicar.
            var blocosParaApagar = primeiraFiada.DasParedes(idsProcessados).ToList();
            if (incluirSegundaFiada)
                blocosParaApagar.AddRange(paredes.BlocosDaFiada(2).DasParedes(idsProcessados));

            using (var transacao = new Transaction(documento, incluirSegundaFiada ? "Lançar 1ª e 2ª fiada (conferência)" : "Lançar 1ª fiada"))
            {
                transacao.Start();
                paredes.Apagar(blocosParaApagar);

                lancamento = LancadorDeBlocos.Lancar(documento, plano, paredes.ProcessadasPorId, configuracao, incluirSegundaFiada);

                // Paredes fora do módulo (juntas variáveis): vermelho na vista ativa, por elemento.
                vistaAceitouAMarca = MarcadorDeParedesForaDoModulo.Marcar(documento, documento.ActiveView, paredes.Processadas, foraDoModulo);
                transacao.Commit();
            }

            MostrarResultadoDoLancamento(plano, lancamento, incluirSegundaFiada, foraDoModulo, vistaAceitouAMarca, documento.ActiveView.Name, configuracao);
            return Result.Succeeded;
        }

        private enum EscolhaDoUsuario
        {
            SoRelatorio,
            LancarPrimeira,
            LancarPrimeiraESegunda,
        }

        /// <summary>Juntas variáveis só das paredes processadas (as vizinhas não recebem blocos nem são pintadas).</summary>
        private static IReadOnlyDictionary<string, List<TrechoComJuntaVariavel>> SoParedesProcessadas(
            IReadOnlyDictionary<string, List<TrechoComJuntaVariavel>> porParede, List<ParedeLida> processadas)
        {
            var idsProcessados = processadas.Select(parede => parede.Eixo.Id).ToHashSet();
            return porParede.Where(item => idsProcessados.Contains(item.Key)).ToDictionary(item => item.Key, item => item.Value);
        }

        private static void MostrarResultadoDoLancamento(
            PlanoDaPrimeiraFiada plano, ResultadoDoLancamento lancamento, bool incluiuSegundaFiada,
            IReadOnlyDictionary<string, List<TrechoComJuntaVariavel>> foraDoModulo, bool vistaAceitouAMarca, string nomeDaVista,
            ConfiguracaoPrimeiraFiada configuracao)
        {
            var linhasIncompletas = plano.Linhas.Count(linha => !linha.PrimeiraFiada.Completa);

            var texto = $"Blocos criados na 1ª fiada: {lancamento.BlocosNaPrimeiraFiada}";
            if (incluiuSegundaFiada)
                texto += $"\nBlocos criados na 2ª fiada (prevista, só para conferência): {lancamento.BlocosNaSegundaFiada}";
            if (linhasIncompletas > 0)
                texto += $"\n\n{linhasIncompletas} linha(s) não fecharam a modulação nem com juntas variáveis: lançadas só as partes que fecharam (ver avisos no relatório).";
            if (lancamento.Avisos.Count > 0)
                texto += "\n\n" + string.Join("\n", lancamento.Avisos);
            texto += "\n\nPara desfazer tudo: Ctrl+Z (uma vez).";

            var janela = new TaskDialog("1ª Fiada")
            {
                MainInstruction = foraDoModulo.Count == 0
                    ? "1ª fiada lançada"
                    : $"1ª fiada lançada — {foraDoModulo.Count} parede(s) fora do módulo, com juntas variáveis",
                MainContent = texto,
            };

            if (foraDoModulo.Count > 0)
            {
                var opcoes = configuracao.ForaDoModulo;
                var linhasDoAviso = foraDoModulo.OrderBy(item => item.Key).Select(item =>
                {
                    var juntas = item.Value.Select(trecho => trecho.JuntaRealCm).ToList();
                    var foraDaFaixa = juntas.Any(junta => !opcoes.JuntaNaFaixaIdeal(junta)) ? "  ⚠ fora da faixa ideal" : "";
                    return $"Parede {item.Key}: juntas de {juntas.Min():0.##} a {juntas.Max():0.##} cm{foraDaFaixa}";
                });

                janela.ExpandedContent =
                    (vistaAceitouAMarca
                        ? $"Paredes pintadas de vermelho na vista \"{nomeDaVista}\" (Sobrepor gráficos › Por elemento):\n"
                        : $"A vista \"{nomeDaVista}\" não aceita sobreposição de gráficos; as paredes não foram pintadas:\n")
                    + string.Join("\n", linhasDoAviso)
                    + $"\n\nFaixa ideal das juntas: {opcoes.JuntaMinimaIdealCm:0.##} a {opcoes.JuntaMaximaIdealCm:0.##} cm."
                    + "\nPara modular sem juntas variáveis, ajuste as medidas de eixo a eixo para múltiplos de 5 cm.";
            }

            janela.Show();
        }

        private static EscolhaDoUsuario MostrarRelatorio(PlanoDaPrimeiraFiada plano, List<ParedeLida> processadas, List<ParedeLida> vizinhas, List<string> avisosDaLeitura, IReadOnlySet<int> encontrosDecididosPorBlocos, double alturaDaFiadaCm)
        {
            var resumo = RelatorioDaPrimeiraFiada.Resumo(plano, processadas, vizinhas, avisosDaLeitura);
            var detalhes = RelatorioDaPrimeiraFiada.Detalhes(plano, processadas, vizinhas, avisosDaLeitura, alturaDaFiadaCm, encontrosDecididosPorBlocos);

            while (true)
            {
                var janela = new TaskDialog("1ª Fiada")
                {
                    MainInstruction = "Cálculo da 1ª fiada",
                    MainContent = resumo +
                                  "\n\nEncontros com vizinhas que já têm blocos seguem esses blocos. Paredes refeitas têm a 1ª fiada atual apagada antes de lançar (Ctrl+Z desfaz tudo).",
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
