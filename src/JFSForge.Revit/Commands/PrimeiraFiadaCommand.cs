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

            var idsProcessados = new HashSet<string>(processadas.Select(parede => parede.Eixo.Id));
            var eixosPorId = processadas.Concat(vizinhas).ToDictionary(parede => parede.Eixo.Id, parede => parede.Eixo);

            // D5: blocos da 1ª fiada das vizinhas decidem quem passa nos encontros com elas.
            var blocosExistentes = LeitorDeBlocosExistentes.Ler(documento, processadas, configuracao.Tolerancias.MargemDeVizinhasCm);
            AvisarParedesProcessadasQueJaTemBlocos(processadas, eixosPorId, blocosExistentes, configuracao, avisosDaLeitura);

            var encontrosDecididosPorBlocos = new HashSet<int>();
            IReadOnlySet<string>? DecisaoPelosBlocos(JFSForge.Core.PrimeiraFiada.Nos.No no)
            {
                var quemPassa = DecisaoPorBlocosExistentes.QuemPassa(no, eixosPorId, blocosExistentes, idsProcessados, configuracao.Tolerancias);
                if (quemPassa != null)
                    encontrosDecididosPorBlocos.Add(no.Id);
                return quemPassa;
            }

            var plano = PlanejadorComPrevisao.Planejar(
                eixosPorId.Values,
                configuracao,
                paredesProcessadas: idsProcessados,
                decisoesFixas: DecisaoPelosBlocos);

            var escolha = MostrarRelatorio(plano, processadas, vizinhas, avisosDaLeitura, encontrosDecididosPorBlocos);
            if (escolha == EscolhaDoUsuario.SoRelatorio)
                return Result.Succeeded;

            var incluirSegundaFiada = escolha == EscolhaDoUsuario.LancarPrimeiraESegunda;
            ResultadoDoLancamento lancamento;
            var foraDoModulo = SoParedesProcessadas(plano.JuntasVariaveisPorParede(), processadas);
            bool vistaAceitouAMarca;

            using (var transacao = new Transaction(documento, incluirSegundaFiada ? "Lançar 1ª e 2ª fiada (conferência)" : "Lançar 1ª fiada"))
            {
                transacao.Start();
                lancamento = LancadorDeBlocos.Lancar(
                    documento, plano,
                    processadas.ToDictionary(parede => parede.Eixo.Id),
                    configuracao.Catalogo,
                    incluirSegundaFiada);

                // Paredes fora do módulo (juntas variáveis): vermelho na vista ativa, por elemento.
                vistaAceitouAMarca = MarcadorDeParedesForaDoModulo.Marcar(documento, documento.ActiveView, processadas, foraDoModulo);
                transacao.Commit();
            }

            MostrarResultadoDoLancamento(plano, lancamento, incluirSegundaFiada, foraDoModulo, vistaAceitouAMarca, documento.ActiveView.Name, configuracao);
            return Result.Succeeded;
        }

        /// <summary>
        /// Enquanto a 5c não existe, o comando não apaga blocos antigos: avisa que lançar de novo vai duplicar.
        /// </summary>
        private static void AvisarParedesProcessadasQueJaTemBlocos(
            List<ParedeLida> processadas,
            IReadOnlyDictionary<string, JFSForge.Core.PrimeiraFiada.Nos.EixoDeParede> eixosPorId,
            List<BlocoExistente> blocosExistentes,
            ConfiguracaoPrimeiraFiada configuracao,
            List<string> avisos)
        {
            var idsProcessados = processadas.Select(parede => parede.Eixo.Id).ToList();

            var blocosPorParede = blocosExistentes
                .Select(bloco => DecisaoPorBlocosExistentes.Dono(bloco, eixosPorId.Keys, eixosPorId, configuracao.Tolerancias))
                .Where(dono => dono != null && idsProcessados.Contains(dono))
                .GroupBy(dono => dono!);

            foreach (var grupo in blocosPorParede)
                avisos.Add($"Parede {grupo.Key} já tem {grupo.Count()} bloco(s) na 1ª fiada. Eles ainda não são apagados: " +
                           "lançar de novo vai duplicar os blocos (apague-os antes).");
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

        private static EscolhaDoUsuario MostrarRelatorio(PlanoDaPrimeiraFiada plano, List<ParedeLida> processadas, List<ParedeLida> vizinhas, List<string> avisosDaLeitura, IReadOnlySet<int> encontrosDecididosPorBlocos)
        {
            var resumo = RelatorioDaPrimeiraFiada.Resumo(plano, processadas, vizinhas, avisosDaLeitura);
            var detalhes = RelatorioDaPrimeiraFiada.Detalhes(plano, processadas, vizinhas, avisosDaLeitura, encontrosDecididosPorBlocos);

            while (true)
            {
                var janela = new TaskDialog("1ª Fiada")
                {
                    MainInstruction = "Cálculo da 1ª fiada",
                    MainContent = resumo +
                                  "\n\nEncontros com vizinhas que já têm blocos seguem esses blocos. Blocos das paredes selecionadas ainda não são apagados.",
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
