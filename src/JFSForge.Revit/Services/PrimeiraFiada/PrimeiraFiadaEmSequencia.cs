using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Core.PrimeiraFiada.Configuracao;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>
    /// 1ª fiada parede por parede, numa ordem (D21) — base dos botões "pela parede inicial" e "pela ordem". Cada parede é
    /// lançada sozinha e vira restrição para a próxima (D5), com as cores da Edição (azul = esperando, verde = pronta).
    /// Lançamento direto (sem relatório interativo): com <paramref name="incluirSegunda"/> também lança a 2ª definitiva
    /// defasada sobre a 1ª. Tudo num TransactionGroup: um Ctrl+Z desfaz.
    /// </summary>
    internal static class PrimeiraFiadaEmSequencia
    {
        /// <summary>Define as paredes, na ordem de processar (já pintadas de azul); null ou vazia = cancelar.</summary>
        public delegate List<Wall>? DefinirOrdem(UIDocument documentoDaInterface, CoresDaEdicao cores, ConfiguracaoPrimeiraFiada configuracao);

        public static Result Executar(UIDocument documentoDaInterface, string titulo, DefinirOrdem definirOrdem, bool incluirSegunda)
        {
            var documento = documentoDaInterface.Document;
            var configuracaoCarregada = RepositorioDeConfiguracao.Carregar(documento);
            var configuracao = configuracaoCarregada.Configuracao;

            using var grupo = new TransactionGroup(documento, titulo);
            grupo.Start();
            var cores = new CoresDaEdicao(documento, documento.ActiveView);

            try
            {
                var ordem = definirOrdem(documentoDaInterface, cores, configuracao);
                if (ordem == null || ordem.Count == 0)
                {
                    grupo.RollBack();
                    return Result.Cancelled;
                }

                var avisos = new List<string>(configuracaoCarregada.Avisos);
                ordem = TirarAsPuladas(documentoDaInterface, ordem, configuracao, titulo, avisos, out var cancelado);
                if (cancelado || ordem.Count == 0)
                {
                    grupo.RollBack();
                    if (!cancelado)
                        TaskDialog.Show(titulo, "Nenhuma parede para lançar.\n\n" + string.Join("\n", avisos));
                    return Result.Cancelled;
                }

                var resultados = ordem
                    .Select(parede => ParedesEmSequencia.ProcessarEPintar(documentoDaInterface, parede, configuracao, FiadasDaEdicao.Primeira, cores, avisarSegundaAntiga: false))
                    .ToList();
                ParedesEmSequencia.RestaurarCores(documento, cores, resultados, primeiraFoiRefeita: true);

                // Direto: mantém a 1ª e, se pedido, lança a 2ª definitiva defasada sobre ela.
                var resultadoDaSegunda = incluirSegunda
                    ? RelancamentoDasFiadas.SegundaSobreAsLancadas(documento, ParedesLancadas(resultados), configuracao)
                    : null;

                grupo.Assimilate();

                MostrarResumo(titulo, resultados, avisos, resultadoDaSegunda);

                var paredesLancadas = ParedesDoComando.TentarLer(documento, ParedesLancadas(resultados), configuracao, out _);
                if (paredesLancadas != null)
                    RevisorDeSubstituicoes.Revisar(documentoDaInterface, paredesLancadas, configuracao, configuracao.AlturaDaFiadaCm);

                return Result.Succeeded;
            }
            catch (Exception erro)
            {
                if (grupo.HasStarted())
                    grupo.RollBack();
                TaskDialog.Show(titulo, $"O lançamento foi desfeito por um erro inesperado:\n{erro.Message}");
                return Result.Failed;
            }
        }

        /// <summary>
        /// D4: paredes que já têm 1ª fiada — Processar/Pular. As puladas e as que não puderam ser lidas saem da ordem (as
        /// puladas continuam vizinhas com blocos, D5).
        /// </summary>
        private static List<Wall> TirarAsPuladas(UIDocument documentoDaInterface, List<Wall> ordem, ConfiguracaoPrimeiraFiada configuracao, string titulo,
                                                 List<string> avisos, out bool cancelado)
        {
            cancelado = false;
            var paredes = ParedesDoComando.TentarLer(documentoDaInterface.Document, ordem, configuracao, out var avisosDaLeitura);
            avisos.AddRange(avisosDaLeitura);
            if (paredes == null)
                return new List<Wall>();

            var primeiraFiada = paredes.BlocosDaFiada(1);
            var puladas = PerguntaDeParedeComBlocos.Perguntar(documentoDaInterface, paredes.Processadas, "1ª fiada",
                primeiraFiada.PorParede.ToDictionary(item => item.Key, item => item.Value.Count), out cancelado);
            if (puladas.Count > 0)
                avisos.Add($"Parede(s) pulada(s) — mantêm os blocos e entram como vizinhas: {string.Join(", ", puladas)}.");

            var lidas = paredes.Processadas.Where(parede => !puladas.Contains(parede.Eixo.Id)).Select(parede => parede.Parede.Id).ToHashSet();
            return ordem.Where(parede => lidas.Contains(parede.Id)).ToList();
        }

        /// <summary>As paredes que foram lançadas sem erro, na ordem.</summary>
        private static List<Wall> ParedesLancadas(List<ResultadoDaEdicaoDaParede> resultados)
            => resultados.Where(resultado => resultado.Erro == null).Select(resultado => resultado.Parede).ToList();

        /// <summary>Resumo curto no fim (sem o relatório interativo): os blocos já estão no modelo; Ctrl+Z desfaz.</summary>
        private static void MostrarResumo(string titulo, List<ResultadoDaEdicaoDaParede> resultados, List<string> avisos, string? resultadoDaSegunda)
        {
            var lancadas = resultados.Count(resultado => resultado.Erro == null);
            var foraDoModulo = resultados.Count(resultado => resultado.ForaDoModulo);
            var comErro = resultados.Count - lancadas;

            var texto = $"1ª fiada: {lancadas} de {resultados.Count} parede(s), {resultados.Sum(resultado => resultado.BlocosNaPrimeira)} bloco(s).";
            if (foraDoModulo > 0)
                texto += $"\n{foraDoModulo} parede(s) fora do módulo (juntas variáveis), marcadas de vermelho.";
            if (comErro > 0)
                texto += $"\n{comErro} parede(s) com problema.";
            if (resultadoDaSegunda != null)
                texto += "\n\n" + resultadoDaSegunda;
            if (avisos.Count > 0)
                texto += "\n\nAVISOS\n" + string.Join("\n", avisos);
            texto += "\n\nPara desfazer tudo: Ctrl+Z (uma vez).";

            TaskDialog.Show(titulo, texto);
        }
    }
}
