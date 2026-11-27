using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Existentes;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using JFSForge.Revit.Application;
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
            if (paredesSelecionadas == null)
                return Result.Cancelled;

            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            var avisos = new List<string>();

            var processadas = paredesSelecionadas.Select(parede => LeitorDeParedes.Ler(parede, avisos)).OfType<ParedeLida>().ToList();
            if (processadas.Count == 0)
            {
                TaskDialog.Show(Titulo, "Nenhuma das paredes selecionadas pôde ser lida.\n\n" + string.Join("\n", avisos));
                return Result.Cancelled;
            }

            var vizinhas = LeitorDeParedes.BuscarVizinhas(documento, processadas, configuracao.Tolerancias)
                .Select(parede => LeitorDeParedes.Ler(parede, avisos))
                .OfType<ParedeLida>()
                .ToList();
            var eixosPorId = processadas.Concat(vizinhas).ToDictionary(parede => parede.Eixo.Id, parede => parede.Eixo);
            var margem = configuracao.Tolerancias.MargemDeVizinhasCm;

            // 1ª fiada existente (de todas as paredes em volta) e 2ª já existente.
            var blocosDaPrimeira = LeitorDeBlocosExistentes.Ler(documento, processadas, margem);
            var primeiraPorParede = BlocoExistente.PorParede(blocosDaPrimeira, eixosPorId, configuracao.Tolerancias);
            var blocosDaSegunda = LeitorDeBlocosExistentes.Ler(documento, processadas, margem, alturaAcimaDaBaseCm: LancadorDeBlocos.AlturaDaFiadaCm);
            var segundaPorParede = BlocoExistente.PorParede(blocosDaSegunda, eixosPorId, configuracao.Tolerancias);

            // Parede sem 1ª fiada: não tem sobre o que gerar a 2ª.
            var semPrimeira = processadas.Where(parede => !primeiraPorParede.ContainsKey(parede.Eixo.Id)).ToList();
            foreach (var parede in semPrimeira)
                avisos.Add($"Parede {parede.Eixo.Id}: não tem 1ª fiada — lance a 1ª antes. Ignorada.");
            processadas = processadas.Except(semPrimeira).ToList();

            // D4: parede que já tem 2ª fiada.
            var puladas = PerguntaDeParedeComBlocos.Perguntar(documentoDaInterface, processadas, "2ª fiada",
                segundaPorParede.ToDictionary(item => item.Key, item => item.Value.Count), out var cancelado);
            if (cancelado)
                return Result.Cancelled;
            processadas = processadas.Where(parede => !puladas.Contains(parede.Eixo.Id)).ToList();

            if (processadas.Count == 0)
            {
                TaskDialog.Show(Titulo, "Nenhuma parede para gerar a 2ª fiada.\n\n" + string.Join("\n", avisos));
                return Result.Cancelled;
            }

            var idsProcessados = processadas.Select(parede => parede.Eixo.Id).ToHashSet();
            var plano = PlanejadorDaSegundaFiada.Planejar(eixosPorId.Values, configuracao, idsProcessados, blocosDaPrimeira);
            avisos.AddRange(plano.Avisos);

            var foraDoModulo = plano.JuntasVariaveisPorParede()
                .Where(item => idsProcessados.Contains(item.Key))
                .ToDictionary(item => item.Key, item => item.Value);

            if (!Confirmar(plano, processadas, foraDoModulo, avisos))
                return Result.Cancelled;

            ResultadoDoLancamento lancamento;
            using (var transacao = new Transaction(documento, "Gerar 2ª fiada"))
            {
                transacao.Start();

                var idsParaApagar = segundaPorParede
                    .Where(item => idsProcessados.Contains(item.Key))
                    .SelectMany(item => item.Value)
                    .Select(bloco => new ElementId(long.Parse(bloco.Identificador)))
                    .ToList();
                if (idsParaApagar.Count > 0)
                    documento.Delete(idsParaApagar);

                lancamento = LancadorDeBlocos.LancarSegundaFiada(documento, plano.Linhas.Select(linha => linha.SegundaFiada),
                    processadas.ToDictionary(parede => parede.Eixo.Id), configuracao.Catalogo);

                MarcadorDeParedesForaDoModulo.Marcar(documento, documento.ActiveView, processadas, foraDoModulo, desmarcarAsQueFecham: false);
                transacao.Commit();
            }

            var texto = $"Blocos criados na 2ª fiada: {lancamento.BlocosNaSegundaFiada}";
            if (foraDoModulo.Count > 0)
                texto += $"\n{foraDoModulo.Count} parede(s) com juntas variáveis na 2ª fiada, marcadas de vermelho.";
            if (lancamento.Avisos.Count > 0)
                texto += "\n\n" + string.Join("\n", lancamento.Avisos);
            texto += "\n\nPara desfazer tudo: Ctrl+Z (uma vez).";
            TaskDialog.Show(Titulo, texto);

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
                $"Linha {linha.Linha.Id} ({string.Join(", ", linha.Linha.Paredes)}): " +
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
    }
}
