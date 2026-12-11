using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Existentes;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using JFSForge.Core.Fluxo;
using JFSForge.Revit.Services.Agrupador;
using JFSForge.Revit.Services.Fluxo;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>
    /// 1ª fiada com todas as paredes de uma vez (base dos botões "1ª" e "1ª + 2ª" na variação "todas juntas"). Lê, calcula,
    /// mostra o relatório e, se o usuário mandar lançar, cria os blocos. Com <c>incluirSegunda</c> também lança a 2ª
    /// definitiva defasada sobre a 1ª, num TransactionGroup (um Ctrl+Z desfaz tudo).
    /// </summary>
    internal static class LancamentoTodasJuntas
    {
        private const string Titulo = "1ª Fiada";

        public static Result Executar(UIDocument documentoDaInterface, bool incluirSegunda)
        {
            var documento = documentoDaInterface.Document;

            var paredesSelecionadas = SelecaoDeParedesEstruturais.Obter(documentoDaInterface, Titulo, "Selecione as paredes estruturais para a 1ª fiada");
            if (paredesSelecionadas != null)
                paredesSelecionadas = PortaoDoAgrupador.ResolverParaFiadas(documentoDaInterface, paredesSelecionadas, Titulo);
            if (paredesSelecionadas == null)
                return Result.Cancelled;

            var configuracaoCarregada = RepositorioDeConfiguracao.Carregar(documento);
            var configuracao = configuracaoCarregada.Configuracao;
            // Cadeia pelos grupos: as outras paredes dos grupos entram como vizinhas, para o cálculo ver os nós delas.
            var copiasDosGrupos = PortaoDoAgrupador.CopiasDosRepresentantes(documento, paredesSelecionadas.Select(LeitorDeParedes.IdDoEixo).ToHashSet());
            var idsDasCopias = copiasDosGrupos.Select(copia => copia.CopiaId).ToHashSet();
            var paredesDasCopias = idsDasCopias
                .Select(id => documento.GetElement(new ElementId(long.Parse(id))) as Wall)
                .OfType<Wall>()
                .Where(parede => paredesSelecionadas.All(selecionada => selecionada.Id != parede.Id));
            var paredes = ParedesDoComando.Ler(documento, paredesSelecionadas.Concat(paredesDasCopias).ToList(), configuracao, Titulo);
            if (paredes == null)
                return Result.Cancelled;
            paredes.TornarVizinhas(idsDasCopias);
            paredes.Avisos.AddRange(configuracaoCarregada.Avisos);

            var primeiraFiada = paredes.BlocosDaFiada(1);

            var paredesPuladas = PerguntaDeParedeComBlocos.Perguntar(documentoDaInterface, paredes.Processadas, "1ª fiada",
                primeiraFiada.PorParede.ToDictionary(item => item.Key, item => item.Value.Count), out var cancelado);
            if (cancelado)
                return Result.Cancelled;

            paredes.TornarVizinhas(paredesPuladas);
            if (paredes.Processadas.Count == 0)
            {
                TaskDialog.Show(Titulo, "Todas as paredes selecionadas foram puladas. O comando não fez nada.");
                return Result.Cancelled;
            }

            var idsProcessados = paredes.IdsProcessados;
            var paredesRefeitas = idsProcessados.Where(primeiraFiada.PorParede.ContainsKey).ToList();
            if (paredesRefeitas.Count > 0)
                paredes.Avisos.Add($"Parede(s) refeita(s) — a 1ª fiada atual será apagada e lançada de novo: {string.Join(", ", paredesRefeitas)}.");
            if (paredesPuladas.Count > 0)
                paredes.Avisos.Add($"Parede(s) pulada(s) — mantêm os blocos e entram como vizinhas: {string.Join(", ", paredesPuladas)}.");

            var encontrosDecididosPorBlocos = new HashSet<int>();
            var plano = PlanejamentoDasFiadas.PlanejarPrimeira(paredes, primeiraFiada, encontrosDecididosPorBlocos, copiasDosGrupos);

            if (!MostrarRelatorio(plano, paredes.Processadas, paredes.Vizinhas, paredes.Avisos, encontrosDecididosPorBlocos, configuracao.AlturaDaFiadaCm, incluirSegunda))
                return Result.Succeeded;

            var foraDoModulo = PlanejamentoDasFiadas.SoDasProcessadas(plano.JuntasVariaveisPorParede(), idsProcessados);
            var blocosParaApagar = primeiraFiada.DasParedes(idsProcessados).ToList();

            ResultadoDoLancamento lancamento;
            bool vistaAceitouAMarca;

            using var grupo = new TransactionGroup(documento, incluirSegunda ? "Lançar 1ª e 2ª fiada" : "Lançar 1ª fiada");
            grupo.Start();

            using (var transacao = new Transaction(documento, "Lançar 1ª fiada"))
            {
                transacao.Start();
                paredes.Apagar(blocosParaApagar);
                lancamento = LancadorDeBlocos.Lancar(documento, plano, paredes.ProcessadasPorId, configuracao, false);
                vistaAceitouAMarca = MarcadorDeParedesForaDoModulo.Marcar(documento, documento.ActiveView, paredes.Processadas, foraDoModulo);
                RepositorioDoFluxo.Concluir(documento, paredes.Processadas.Select(parede => parede.Parede), EtapaDaParede.Fiadas);
                transacao.Commit();
            }

            // 2ª definitiva defasada: relê a 1ª que acabou de ser lançada e gera a 2ª sobre ela.
            string? resultadoDaSegunda = incluirSegunda
                ? RelancamentoDasFiadas.SegundaSobreAsLancadas(documento, paredes.Processadas.Select(parede => parede.Parede), configuracao)
                : null;

            grupo.Assimilate();

            MostrarResultadoDoLancamento(plano, lancamento, resultadoDaSegunda, foraDoModulo, vistaAceitouAMarca, documento.ActiveView.Name, configuracao);

            RevisorDeSubstituicoes.Revisar(documentoDaInterface, paredes, configuracao, configuracao.AlturaDaFiadaCm);
            if (!incluirSegunda)
                FiadasMudaram.Primeira(documentoDaInterface.Application, documento, paredes.Processadas.Select(parede => parede.Parede));
            else
                FiadasMudaram.PrimeiraESegunda(documentoDaInterface.Application, documento, paredes.Processadas.Select(parede => parede.Parede));
            return Result.Succeeded;
        }

        /// <summary>Relatório do cálculo; true = lançar. Sem a escolha de conferência (quem decide 1ª vs 1ª+2ª é o botão).</summary>
        private static bool MostrarRelatorio(PlanoDaPrimeiraFiada plano, List<ParedeLida> processadas, List<ParedeLida> vizinhas, List<string> avisosDaLeitura,
                                             IReadOnlySet<int> encontrosDecididosPorBlocos, double alturaDaFiadaCm, bool incluirSegunda)
        {
            var resumo = RelatorioDaPrimeiraFiada.Resumo(plano, processadas, vizinhas, avisosDaLeitura);
            var detalhes = RelatorioDaPrimeiraFiada.Detalhes(plano, processadas, vizinhas, avisosDaLeitura, alturaDaFiadaCm, encontrosDecididosPorBlocos);

            while (true)
            {
                var janela = new TaskDialog(Titulo)
                {
                    MainInstruction = incluirSegunda ? "Cálculo da 1ª fiada (a 2ª será gerada em seguida)" : "Cálculo da 1ª fiada",
                    MainContent = resumo +
                                  "\n\nEncontros com vizinhas que já têm blocos seguem esses blocos. Paredes refeitas têm a 1ª fiada atual apagada antes de lançar (Ctrl+Z desfaz tudo).",
                    ExpandedContent = detalhes,
                    CommonButtons = TaskDialogCommonButtons.Close,
                };
                janela.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, incluirSegunda ? "Lançar a 1ª e a 2ª fiada" : "Lançar a 1ª fiada");
                janela.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, "Copiar o relatório completo", "Copia o texto e volta para esta janela.");

                switch (janela.Show())
                {
                    case TaskDialogResult.CommandLink1:
                        return true;
                    case TaskDialogResult.CommandLink2:
                        System.Windows.Clipboard.SetText(resumo + "\n\n" + detalhes);
                        continue;
                    default:
                        return false;
                }
            }
        }

        private static void MostrarResultadoDoLancamento(
            PlanoDaPrimeiraFiada plano, ResultadoDoLancamento lancamento, string? resultadoDaSegunda,
            IReadOnlyDictionary<string, List<TrechoComJuntaVariavel>> foraDoModulo, bool vistaAceitouAMarca, string nomeDaVista,
            ConfiguracaoPrimeiraFiada configuracao)
        {
            var linhasIncompletas = plano.Linhas.Count(linha => !linha.PrimeiraFiada.Completa);

            var texto = $"Blocos criados na 1ª fiada: {lancamento.BlocosNaPrimeiraFiada}";
            if (resultadoDaSegunda != null)
                texto += "\n" + resultadoDaSegunda;
            if (linhasIncompletas > 0)
                texto += $"\n\n{linhasIncompletas} linha(s) não fecharam a modulação nem com juntas variáveis: lançadas só as partes que fecharam (ver avisos no relatório).";
            if (lancamento.Avisos.Count > 0)
                texto += "\n\n" + string.Join("\n", lancamento.Avisos);
            texto += "\n\nPara desfazer tudo: Ctrl+Z (uma vez).";

            var janela = new TaskDialog(Titulo)
            {
                MainInstruction = foraDoModulo.Count == 0
                    ? (resultadoDaSegunda != null ? "1ª e 2ª fiada lançadas" : "1ª fiada lançada")
                    : $"Fiada lançada — {foraDoModulo.Count} parede(s) fora do módulo, com juntas variáveis",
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
    }
}
