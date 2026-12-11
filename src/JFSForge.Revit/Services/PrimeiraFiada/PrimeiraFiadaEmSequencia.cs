using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Core.Fluxo;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Revit.Services.Agrupador;
using JFSForge.Revit.Services.Fluxo;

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
                // Grupos (10/12): uma parede por grupo, na ordem escolhida; cada uma vê os nós das cópias e o grupo é replicado na
                // hora (como no automático), sem editor de grupos.
                var familiaDe = LancamentoAutomatico.Familias(documento, configuracao);
                var bloqueadas = ordem.Select(parede => familiaDe(parede)).OfType<FamiliaLida>().Where(f => f.Avaliada.Bloqueada).Distinct().ToList();
                if (bloqueadas.Count > 0)
                {
                    grupo.RollBack();
                    PortaoDoAgrupador.AvisarBloqueio(documentoDaInterface, bloqueadas, titulo);
                    return Result.Cancelled;
                }
                var unidades = LancamentoAutomatico.Ordenar(ordem, familiaDe, gruposMaioresPrimeiro: false);
                ordem = TirarAsPuladas(documentoDaInterface, unidades.Select(unidade => unidade.Parede).ToList(), configuracao, titulo, avisos, out var cancelado);
                if (cancelado || ordem.Count == 0)
                {
                    grupo.RollBack();
                    if (!cancelado)
                        TaskDialog.Show(titulo, "Nenhuma parede para lançar.\n\n" + string.Join("\n", avisos));
                    return Result.Cancelled;
                }

                var unidadePorParede = unidades.ToDictionary(unidade => unidade.Parede.Id);
                var resultados = new List<ResultadoDaEdicaoDaParede>();
                var replicadas = new List<Wall>();
                foreach (var parede in ordem)
                {
                    var unidade = unidadePorParede[parede.Id];
                    var copias = LancamentoAutomatico.Copias(unidade);
                    // Só a 1ª parede por parede; a 2ª vem no fim, de todas juntas (ficou ótima com portas e janelas).
                    var resultado = ParedesEmSequencia.ProcessarEPintar(documentoDaInterface, parede, configuracao,
                        FiadasDaEdicao.Primeira, cores, avisarSegundaAntiga: false, copias);
                    resultados.Add(resultado);
                    if (resultado.Erro == null)
                        replicadas.AddRange(LancamentoAutomatico.ReplicarNaHora(documento, unidade, copias, configuracao, avisos));
                }
                ParedesEmSequencia.RestaurarCores(documento, cores, resultados, primeiraFoiRefeita: true);
                RegistrarEtapa(documento, ParedesLancadas(resultados).Concat(replicadas).ToList());
                var idsLancados = ParedesLancadas(resultados).Select(parede => parede.Id).ToHashSet();
                string? resultadoDaSegunda = incluirSegunda
                    ? LancamentoAutomatico.SegundaDeTodasEReplicar(documento,
                        ordem.Where(parede => idsLancados.Contains(parede.Id)).Select(parede => unidadePorParede[parede.Id]).ToList(), configuracao, avisos)
                    : null;
                if (replicadas.Count > 0)
                    avisos.Add($"{replicadas.Count} cópia(s) de grupo receberam os blocos na hora.");

                grupo.Assimilate();

                MostrarResumo(titulo, resultados, avisos, resultadoDaSegunda);
                // Fluxo por lote: as paredes lançadas viram o lote da colmeia (docs/fluxo-por-lote.md).
                var lancadasIds = ParedesLancadas(resultados).Select(parede => parede.Id).ToHashSet();
                var semLote = SessaoDoLote.Iniciar(documentoDaInterface.Application,
                    ordem.Where(parede => lancadasIds.Contains(parede.Id)).Select(parede => unidadePorParede[parede.Id]));
                if (semLote != null)
                    TaskDialog.Show(titulo, semLote);

                var paredesLancadas = ParedesDoComando.TentarLer(documento, ParedesLancadas(resultados), configuracao, out _);
                if (paredesLancadas != null)
                    RevisorDeSubstituicoes.Revisar(documentoDaInterface, paredesLancadas, configuracao, configuracao.AlturaDaFiadaCm);
                if (!incluirSegunda)
                    FiadasMudaram.Primeira(documentoDaInterface.Application, documento, ParedesLancadas(resultados).Concat(replicadas));
                else
                    FiadasMudaram.PrimeiraESegunda(documentoDaInterface.Application, documento, ParedesLancadas(resultados).Concat(replicadas));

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

        /// <summary>G16: as paredes lançadas ficam com a etapa fiadas feita (e as seguintes reabertas).</summary>
        private static void RegistrarEtapa(Document documento, List<Wall> lancadas)
        {
            if (lancadas.Count == 0)
                return;
            using var transacao = new Transaction(documento, "Fluxo da parede · fiadas");
            transacao.Start();
            RepositorioDoFluxo.Concluir(documento, lancadas, EtapaDaParede.Fiadas);
            transacao.Commit();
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
