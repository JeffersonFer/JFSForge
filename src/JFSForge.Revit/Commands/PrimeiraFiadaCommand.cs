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

            var eixosPorId = processadas.Concat(vizinhas).ToDictionary(parede => parede.Eixo.Id, parede => parede.Eixo);

            // Blocos da 1ª fiada já lançados, agrupados pela parede dona (geométrica, D6).
            var blocosExistentes = LeitorDeBlocosExistentes.Ler(documento, processadas, configuracao.Tolerancias.MargemDeVizinhasCm);
            var blocosPorParede = BlocoExistente.PorParede(blocosExistentes, eixosPorId, configuracao.Tolerancias);

            // D4: parede selecionada que já tem 1ª fiada — perguntar antes de qualquer cálculo. As puladas viram vizinhas
            // (os blocos delas passam a ser restrição, D5).
            var paredesPuladas = PerguntarParedesQueJaTemBlocos(documentoDaInterface, processadas, blocosPorParede, out var cancelado);
            if (cancelado)
                return Result.Cancelled;

            vizinhas = vizinhas.Concat(processadas.Where(parede => paredesPuladas.Contains(parede.Eixo.Id))).ToList();
            processadas = processadas.Where(parede => !paredesPuladas.Contains(parede.Eixo.Id)).ToList();
            if (processadas.Count == 0)
            {
                TaskDialog.Show("1ª Fiada", "Todas as paredes selecionadas foram puladas. O comando não fez nada.");
                return Result.Cancelled;
            }

            var idsProcessados = new HashSet<string>(processadas.Select(parede => parede.Eixo.Id));
            var paredesRefeitas = idsProcessados.Where(blocosPorParede.ContainsKey).ToList();
            if (paredesRefeitas.Count > 0)
                avisosDaLeitura.Add($"Parede(s) refeita(s) — a 1ª fiada atual será apagada e lançada de novo: {string.Join(", ", paredesRefeitas)}.");
            if (paredesPuladas.Count > 0)
                avisosDaLeitura.Add($"Parede(s) pulada(s) — mantêm os blocos e entram como vizinhas: {string.Join(", ", paredesPuladas)}.");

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

            // D4: ao refazer, apaga SOMENTE os blocos das paredes processadas — a 1ª fiada sempre; a 2ª (de conferência)
            // só quando ela também vai ser lançada, para não duplicar.
            var blocosParaApagar = blocosPorParede
                .Where(item => idsProcessados.Contains(item.Key))
                .SelectMany(item => item.Value)
                .ToList();
            if (incluirSegundaFiada)
            {
                var blocosDaSegunda = LeitorDeBlocosExistentes.Ler(documento, processadas, configuracao.Tolerancias.MargemDeVizinhasCm,
                                                                   alturaAcimaDaBaseCm: LancadorDeBlocos.AlturaDaFiadaCm);
                blocosParaApagar.AddRange(BlocoExistente.PorParede(blocosDaSegunda, eixosPorId, configuracao.Tolerancias)
                    .Where(item => idsProcessados.Contains(item.Key))
                    .SelectMany(item => item.Value));
            }

            using (var transacao = new Transaction(documento, incluirSegundaFiada ? "Lançar 1ª e 2ª fiada (conferência)" : "Lançar 1ª fiada"))
            {
                transacao.Start();
                var idsParaApagar = blocosParaApagar.Select(bloco => new ElementId(long.Parse(bloco.Identificador))).ToList();
                if (idsParaApagar.Count > 0)
                    documento.Delete(idsParaApagar);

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
        /// D4: para cada parede selecionada que já tem 1ª fiada, centraliza a vista, destaca a parede (seleção — nada é
        /// gravado no modelo) e pergunta: Processar / Pular / Processar todas as restantes / Pular todas as restantes.
        /// Todas as perguntas acontecem antes do cálculo. Devolve os ids das paredes puladas.
        /// </summary>
        private static IReadOnlySet<string> PerguntarParedesQueJaTemBlocos(
            UIDocument documentoDaInterface, List<ParedeLida> processadas,
            IReadOnlyDictionary<string, List<BlocoExistente>> blocosPorParede, out bool cancelado)
        {
            cancelado = false;
            var puladas = new HashSet<string>();
            var comBlocos = processadas.Where(parede => blocosPorParede.ContainsKey(parede.Eixo.Id)).ToList();
            if (comBlocos.Count == 0)
                return puladas;

            var selecaoOriginal = documentoDaInterface.Selection.GetElementIds();
            bool? respostaParaAsRestantes = null; // true = processar todas; false = pular todas

            try
            {
                for (var indice = 0; indice < comBlocos.Count; indice++)
                {
                    var parede = comBlocos[indice];

                    if (respostaParaAsRestantes.HasValue)
                    {
                        if (!respostaParaAsRestantes.Value)
                            puladas.Add(parede.Eixo.Id);
                        continue;
                    }

                    documentoDaInterface.ShowElements(parede.Parede.Id);
                    documentoDaInterface.Selection.SetElementIds(new List<ElementId> { parede.Parede.Id });
                    documentoDaInterface.RefreshActiveView();

                    var janela = new TaskDialog("1ª Fiada — parede com blocos")
                    {
                        MainInstruction = $"A parede {parede.Eixo.Id} (destacada) já tem 1ª fiada ({blocosPorParede[parede.Eixo.Id].Count} blocos).",
                        MainContent = $"Parede {indice + 1} de {comBlocos.Count} com blocos.\n\n" +
                                      "Processar: apaga a 1ª fiada dela e lança de novo.\n" +
                                      "Pular: mantém os blocos; ela entra como vizinha (os blocos dela mandam nos encontros).",
                        CommonButtons = TaskDialogCommonButtons.Cancel,
                    };
                    janela.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Processar esta parede");
                    janela.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, "Pular esta parede");
                    if (comBlocos.Count - indice > 1)
                    {
                        janela.AddCommandLink(TaskDialogCommandLinkId.CommandLink3, "Processar esta e todas as restantes");
                        janela.AddCommandLink(TaskDialogCommandLinkId.CommandLink4, "Pular esta e todas as restantes");
                    }

                    switch (janela.Show())
                    {
                        case TaskDialogResult.CommandLink1:
                            break;
                        case TaskDialogResult.CommandLink2:
                            puladas.Add(parede.Eixo.Id);
                            break;
                        case TaskDialogResult.CommandLink3:
                            respostaParaAsRestantes = true;
                            break;
                        case TaskDialogResult.CommandLink4:
                            respostaParaAsRestantes = false;
                            puladas.Add(parede.Eixo.Id);
                            break;
                        default:
                            cancelado = true;
                            return puladas;
                    }
                }
            }
            finally
            {
                documentoDaInterface.Selection.SetElementIds(selecaoOriginal);
            }

            return puladas;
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
