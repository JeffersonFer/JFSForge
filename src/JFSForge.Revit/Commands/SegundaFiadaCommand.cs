using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Revit.Services.Elevacoes;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Existentes;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using JFSForge.Revit.Application;
using JFSForge.Core.Fluxo;
using JFSForge.Revit.Services.Agrupador;
using JFSForge.Revit.Services.Fluxo;
using JFSForge.Revit.Services.PrimeiraFiada;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// Gerar 2ª fiada para paredes que já têm a 1ª (consolidação, D13): quem passa na 1ª vem dos blocos existentes, a 2ª é
    /// o inverso, e cada trecho escolhe a modulação que amarra melhor com as juntas reais da 1ª. Uma transação (Ctrl+Z).
    /// Parede que já tem 2ª fiada: pergunta Processar/Pular (D4); ao processar, apaga só a 2ª dela.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    internal class SegundaFiadaCommand : IExternalCommand
    {
        private const string Titulo = "2ª Fiada";

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            if (!ControleExpiracao.EstaValido())
            {
                TaskDialog.Show("JFS Forge - Versão Expirada", ControleExpiracao.ObterMensagemExpiracao());
                return Result.Failed;
            }

            var documentoDaInterface = commandData.Application.ActiveUIDocument;
            var documento = documentoDaInterface.Document;

            var paredesSelecionadas = SelecaoDeParedesEstruturais.Obter(documentoDaInterface, Titulo, "Selecione as paredes estruturais para a 2ª fiada");
            if (paredesSelecionadas != null)
                paredesSelecionadas = PortaoDoAgrupador.ResolverParaFiadas(documentoDaInterface, paredesSelecionadas, Titulo);
            if (paredesSelecionadas == null)
                return Result.Cancelled;

            var configuracaoCarregada = RepositorioDeConfiguracao.Carregar(documento);
            var configuracao = configuracaoCarregada.Configuracao;
            var paredes = ParedesDoComando.Ler(documento, paredesSelecionadas, configuracao, Titulo);
            if (paredes == null)
                return Result.Cancelled;
            paredes.Avisos.AddRange(configuracaoCarregada.Avisos);

            // 1ª fiada existente (de todas as paredes em volta) e 2ª já existente.
            var primeiraFiada = paredes.BlocosDaFiada(1);
            var segundaFiada = paredes.BlocosDaFiada(2);

            // Parede sem 1ª fiada: não tem sobre o que gerar a 2ª.
            var semPrimeira = paredes.Processadas.Where(parede => !primeiraFiada.PorParede.ContainsKey(parede.Eixo.Id)).Select(parede => parede.Eixo.Id).ToHashSet();
            foreach (var paredeId in semPrimeira)
                paredes.Avisos.Add($"{NomesDasParedes.De(documento, paredeId)}: não tem 1ª fiada — lance a 1ª antes. Ignorada.");
            paredes.TornarVizinhas(semPrimeira);

            // 11/12 (regra do usuário): a 2ª é sempre recriada a partir da 1ª que está no modelo, sem perguntar — a 1ª pode ter
            // sido editada à mão. A 2ª antiga das paredes processadas é apagada no lançamento.

            if (paredes.Processadas.Count == 0)
            {
                TaskDialog.Show(Titulo, "Nenhuma parede para gerar a 2ª fiada.\n\n" + string.Join("\n", paredes.Avisos));
                return Result.Cancelled;
            }

            var idsProcessados = paredes.IdsProcessados;
            var plano = PlanejamentoDasFiadas.PlanejarSegunda(paredes, primeiraFiada);
            paredes.Avisos.AddRange(plano.Avisos);

            var foraDoModulo = PlanejamentoDasFiadas.SoDasProcessadas(plano.JuntasVariaveisPorParede(), idsProcessados);

            if (!Confirmar(plano, paredes.Processadas, foraDoModulo, paredes.Avisos))
                return Result.Cancelled;

            ResultadoDoLancamento lancamento;
            using (var transacao = new Transaction(documento, "Gerar 2ª fiada"))
            {
                transacao.Start();
                paredes.Apagar(segundaFiada.DasParedes(idsProcessados));

                lancamento = LancadorDeBlocos.LancarSegundaFiada(documento, plano.Linhas.Select(linha => linha.SegundaFiada),
                    paredes.ProcessadasPorId, configuracao);

                MarcadorDeParedesForaDoModulo.Marcar(documento, documento.ActiveView, paredes.Processadas, foraDoModulo, desmarcarAsQueFecham: false);
                RepositorioDoFluxo.Concluir(documento, paredes.Processadas.Select(parede => parede.Parede), EtapaDaParede.Fiadas);
                transacao.Commit();
            }

            var texto = $"Blocos criados na 2ª fiada: {lancamento.BlocosNaSegundaFiada}";
            if (foraDoModulo.Count > 0)
                texto += $"\n{foraDoModulo.Count} parede(s) com juntas variáveis na 2ª fiada, marcadas de vermelho.";
            if (lancamento.Avisos.Count > 0)
                texto += "\n\n" + string.Join("\n", lancamento.Avisos);
            texto += "\n\nPara desfazer tudo: Ctrl+Z (uma vez).";
            TaskDialog.Show(Titulo, texto);

            RevisorDeSubstituicoes.Revisar(documentoDaInterface, paredes, configuracao, configuracao.AlturaDaFiadaCm);
            FiadasMudaram.PrimeiraESegunda(commandData.Application, documento, paredes.Processadas.Select(parede => parede.Parede));
            return Result.Succeeded;
        }

        private static bool Confirmar(PlanoDaSegundaFiada plano, List<ParedeLida> processadas,
                                      IReadOnlyDictionary<string, List<TrechoComJuntaVariavel>> foraDoModulo, List<string> avisos)
        {
            var linhasIncompletas = plano.Linhas.Count(linha => !linha.SegundaFiada.Completa);
            var quantidadeDePecas = plano.Linhas.Sum(linha => linha.SegundaFiada.Pecas.Count(peca => processadas.Any(parede => parede.Eixo.Id == peca.ParedeId)));
            var juntasAPrumo = plano.Linhas.Sum(linha => linha.MotivosDeAmarracao.Count(motivo => motivo.Contains("a prumo")));

            var resumo = $"Paredes: {processadas.Count} | peças na 2ª fiada: {quantidadeDePecas}\n" +
                         $"Linhas incompletas: {linhasIncompletas} | linhas com junta a prumo: {juntasAPrumo}\n" +
                         $"Paredes fora do módulo (juntas variáveis): {foraDoModulo.Count}\n" +
                         $"Tempo de cálculo: {plano.Tempo.TotalMilliseconds:0} ms";

            var detalhes = string.Join("\n", plano.Linhas.Select(linha =>
                $"Linha {linha.Linha.Id} ({string.Join(", ", linha.Linha.Paredes)}){DescricaoDosLados(linha.Lados)}: " +
                $"{string.Join(" ", linha.SegundaFiada.Pecas.Select(peca => peca.Peca.ComprimentoCm))}" +
                (linha.MotivosDeAmarracao.Count > 0 ? $" — {string.Join("; ", linha.MotivosDeAmarracao)}" : "")));
            if (avisos.Count > 0)
                detalhes += "\n\nAVISOS\n" + string.Join("\n", avisos);

            var janela = new TaskDialog(Titulo)
            {
                MainInstruction = "Gerar a 2ª fiada sobre a 1ª existente",
                MainContent = resumo,
                ExpandedContent = detalhes,
                CommonButtons = TaskDialogCommonButtons.Cancel,
            };
            janela.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Lançar a 2ª fiada");
            janela.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, "Copiar o relatório e cancelar");

            switch (janela.Show())
            {
                case TaskDialogResult.CommandLink1:
                    return true;
                case TaskDialogResult.CommandLink2:
                    System.Windows.Clipboard.SetText(resumo + "\n\n" + detalhes);
                    return false;
                default:
                    return false;
            }
        }

        /// <summary>" — defasada →←" (lado de cada trecho; D18).</summary>
        private static string DescricaoDosLados(IReadOnlyList<string> lados)
            => lados.Count == 0 ? "" : $" — defasada {string.Join("", lados)}";
    }
}
