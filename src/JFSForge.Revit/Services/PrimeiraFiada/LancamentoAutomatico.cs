using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Core.Fluxo;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using JFSForge.Revit.Services.Agrupador;
using JFSForge.Revit.Services.Elevacoes;
using JFSForge.Revit.Services.Fluxo;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>
    /// 1ª + 2ª automático (10/12, regra do usuário): sem escolher parede inicial. Os grupos vão primeiro, dos mais numerosos
    /// para os menores; depois as paredes sem grupo, na ordem da seleção. Cada parede é lançada (1ª + 2ª) seguindo os blocos
    /// que já estão em volta dela E em volta das cópias do grupo dela; o grupo é replicado na hora, então a próxima parede já
    /// encontra os blocos no modelo (D5). Sem editor de grupos e sem cadeia do OK. Tudo num TransactionGroup: um Ctrl+Z desfaz.
    /// </summary>
    internal static class LancamentoAutomatico
    {
        internal sealed record Unidade(Wall Parede, FamiliaLida? Familia, int OrdemNaSelecao);

        public static Result Executar(UIDocument documentoDaInterface, string titulo)
        {
            var documento = documentoDaInterface.Document;
            var selecionadas = SelecaoDeParedesEstruturais.Obter(documentoDaInterface, titulo, "Selecione as paredes estruturais para a 1ª + 2ª automático");
            if (selecionadas == null || selecionadas.Count == 0)
                return Result.Cancelled;

            var configuracaoCarregada = RepositorioDeConfiguracao.Carregar(documento);
            var configuracao = configuracaoCarregada.Configuracao;
            var avisos = new List<string>(configuracaoCarregada.Avisos);

            var familiaDe = Familias(documento, configuracao);

            var bloqueadas = selecionadas.Select(parede => familiaDe(parede)).OfType<FamiliaLida>().Where(f => f.Avaliada.Bloqueada).Distinct().ToList();
            if (bloqueadas.Count > 0)
            {
                PortaoDoAgrupador.AvisarBloqueio(documentoDaInterface, bloqueadas, titulo);
                return Result.Cancelled;
            }

            var unidades = Ordenar(selecionadas, familiaDe);
            if (!PerguntarPelasQueTemBlocos(documentoDaInterface, unidades, configuracao, avisos, out var cancelado) || cancelado)
                return Result.Cancelled;
            if (unidades.Count == 0)
            {
                TaskDialog.Show(titulo, "Nenhuma parede para lançar.\n\n" + string.Join("\n", avisos));
                return Result.Cancelled;
            }

            using var grupo = new TransactionGroup(documento, titulo);
            grupo.Start();
            var cores = new CoresDaEdicao(documento, documento.ActiveView);
            try
            {
                using (var transacao = new Transaction(documento, "Paredes esperando"))
                {
                    transacao.Start();
                    foreach (var unidade in unidades)
                        cores.MarcarComoPendente(unidade.Parede);
                    transacao.Commit();
                }

                var resultados = new List<ResultadoDaEdicaoDaParede>();
                var replicadas = new List<Wall>();
                foreach (var unidade in unidades)
                {
                    var copias = Copias(unidade);
                    var resultado = ParedesEmSequencia.ProcessarEPintar(documentoDaInterface, unidade.Parede, configuracao,
                        FiadasDaEdicao.Primeira, cores, avisarSegundaAntiga: false, copias);
                    resultados.Add(resultado);
                    if (resultado.Erro != null || unidade.Familia == null)
                        continue;

                    replicadas.AddRange(ReplicarNaHora(documento, unidade, copias, configuracao, avisos));
                }

                ParedesEmSequencia.RestaurarCores(documento, cores, resultados, primeiraFoiRefeita: true);
                var lancadas = resultados.Where(resultado => resultado.Erro == null).Select(resultado => resultado.Parede).ToList();
                var idsLancados = lancadas.Select(parede => parede.Id).ToHashSet();
                var segunda = SegundaDeTodasEReplicar(documento, unidades.Where(unidade => idsLancados.Contains(unidade.Parede.Id)).ToList(), configuracao, avisos);
                using (var transacao = new Transaction(documento, "Fluxo da parede · fiadas"))
                {
                    transacao.Start();
                    RepositorioDoFluxo.Concluir(documento, lancadas.Concat(replicadas), EtapaDaParede.Fiadas);
                    transacao.Commit();
                }

                grupo.Assimilate();

                MostrarResumo(documento, titulo, unidades, resultados, replicadas.Count, avisos, segunda);
                // Fluxo por lote: as paredes lançadas viram o lote da colmeia (docs/fluxo-por-lote.md).
                var lancadasIds = resultados.Where(resultado => resultado.Erro == null).Select(resultado => resultado.Parede.Id).ToHashSet();
                var semLote = SessaoDoLote.Iniciar(documentoDaInterface.Application, unidades.Where(unidade => lancadasIds.Contains(unidade.Parede.Id)));
                if (semLote != null)
                    TaskDialog.Show(titulo, semLote);
                var todas = lancadas.Concat(replicadas).ToList();
                var paredesLancadas = ParedesDoComando.TentarLer(documento, lancadas, configuracao, out _);
                if (paredesLancadas != null)
                    RevisorDeSubstituicoes.Revisar(documentoDaInterface, paredesLancadas, configuracao, configuracao.AlturaDaFiadaCm);
                FiadasMudaram.PrimeiraESegunda(documentoDaInterface.Application, documento, todas);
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

        internal delegate FamiliaLida? FiliaDe(Wall parede);

        /// <summary>Uma parede por grupo; grupos com mais paredes primeiro (empate: ordem da seleção); depois as sem grupo.</summary>
        internal static List<Unidade> Ordenar(List<Wall> selecionadas, FiliaDe familiaDe, bool gruposMaioresPrimeiro = true)
        {
            var vistas = new HashSet<FamiliaLida>();
            var unidades = new List<Unidade>();
            for (var i = 0; i < selecionadas.Count; i++)
            {
                var familia = familiaDe(selecionadas[i]);
                if (familia == null || vistas.Add(familia))
                    unidades.Add(new Unidade(selecionadas[i], familia, i));
            }
            if (!gruposMaioresPrimeiro)
                return unidades;
            return unidades
                .OrderBy(unidade => unidade.Familia == null ? 1 : 0)
                .ThenByDescending(unidade => unidade.Familia?.Avaliada.Paredes.Count ?? 0)
                .ThenBy(unidade => unidade.OrdemNaSelecao)
                .ToList();
        }

        /// <summary>
        /// 2ª de todas as paredes lançadas juntas, sobre a 1ª já no modelo (como no fluxo antigo, que ficou ótimo com portas e
        /// janelas), e os grupos replicados de novo para as cópias levarem a 2ª. Devolve o texto para o resumo.
        /// </summary>
        internal static string SegundaDeTodasEReplicar(Document documento, IReadOnlyList<Unidade> lancadas, ConfiguracaoPrimeiraFiada configuracao, List<string> avisos,
            Action<int, int, string>? progresso = null)
        {
            if (lancadas.Count == 0)
                return "";
            progresso?.Invoke(0, 0, "2ª fiada de todas as paredes…");
            var texto = RelancamentoDasFiadas.SegundaSobreAsLancadas(documento, lancadas.Select(unidade => unidade.Parede), configuracao);
            var comGrupo = lancadas.Where(unidade => unidade.Familia != null).ToList();
            for (var i = 0; i < comGrupo.Count; i++)
            {
                progresso?.Invoke(i, comGrupo.Count, $"Replicando a 2ª · grupo {comGrupo[i].Familia!.Nome}");
                ReplicarNaHora(documento, comGrupo[i], Copias(comGrupo[i]), configuracao, avisos);
            }
            return texto;
        }

        /// <summary>Replica o grupo a partir da parede recém-lançada (as cópias recebem os blocos dela); devolve as cópias.</summary>
        internal static List<Wall> ReplicarNaHora(Document documento, Unidade unidade, List<CopiaDeGrupo> copias, ConfiguracaoPrimeiraFiada configuracao, List<string> avisos)
        {
            if (unidade.Familia == null)
                return new List<Wall>();
            using var transacao = new Transaction(documento, $"Replicar grupo {unidade.Familia.Nome}");
            transacao.Start();
            var replicacao = ReplicadorDeFamilia.Replicar(documento,
                unidade.Familia.Avaliada.ComReferencia(LeitorDeParedes.IdDoEixo(unidade.Parede)), configuracao);
            avisos.AddRange(replicacao.Avisos.Select(aviso => $"Grupo {unidade.Familia.Nome}: {aviso}"));
            var dasCopias = copias.Select(copia => documento.GetElement(new ElementId(long.Parse(copia.CopiaId))) as Wall).OfType<Wall>().ToList();
            RepositorioDoFluxo.Copiar(documento, unidade.Parede, dasCopias);
            transacao.Commit();
            return dasCopias;
        }

        /// <summary>Famílias do agrupador (null = desligado) e a função que diz o grupo de uma parede.</summary>
        internal static FiliaDe Familias(Document documento, ConfiguracaoPrimeiraFiada configuracao)
        {
            var dados = RepositorioDoAgrupador.Carregar(documento);
            var leitura = dados.Ligado ? LeitorDeFamilias.Ler(documento, configuracao, dados) : null;
            return parede => leitura?.ComRepeticao.FirstOrDefault(f => f.Avaliada.Parede(LeitorDeParedes.IdDoEixo(parede)) is not null);
        }

        /// <summary>As outras paredes do grupo, com o sentido delas em relação à parede lançada.</summary>
        internal static List<CopiaDeGrupo> Copias(Unidade unidade)
        {
            if (unidade.Familia == null)
                return new List<CopiaDeGrupo>();
            var id = LeitorDeParedes.IdDoEixo(unidade.Parede);
            var lancada = unidade.Familia.Avaliada.Parede(id)!;
            return unidade.Familia.Avaliada.Paredes.Where(parede => parede.Id != id)
                .Select(parede => new CopiaDeGrupo(parede.Id, id, parede.Sentido != lancada.Sentido)).ToList();
        }

        /// <summary>D4: paredes que já têm 1ª fiada — Processar/Pular. As puladas saem (continuam como vizinhas com blocos).</summary>
        private static bool PerguntarPelasQueTemBlocos(UIDocument documentoDaInterface, List<Unidade> unidades, ConfiguracaoPrimeiraFiada configuracao,
                                                       List<string> avisos, out bool cancelado)
        {
            cancelado = false;
            var paredes = ParedesDoComando.TentarLer(documentoDaInterface.Document, unidades.Select(unidade => unidade.Parede).ToList(), configuracao, out var avisosDaLeitura);
            avisos.AddRange(avisosDaLeitura);
            if (paredes == null)
                return false;

            var primeiraFiada = paredes.BlocosDaFiada(1);
            var puladas = PerguntaDeParedeComBlocos.Perguntar(documentoDaInterface, paredes.Processadas, "1ª fiada",
                primeiraFiada.PorParede.ToDictionary(item => item.Key, item => item.Value.Count), out cancelado);
            if (puladas.Count > 0)
                avisos.Add($"Parede(s) pulada(s) — mantêm os blocos e entram como vizinhas: {string.Join(", ", puladas)}.");

            var lidas = paredes.Processadas.Where(parede => !puladas.Contains(parede.Eixo.Id)).Select(parede => parede.Parede.Id).ToHashSet();
            unidades.RemoveAll(unidade => !lidas.Contains(unidade.Parede.Id));
            return true;
        }

        private static void MostrarResumo(Document documento, string titulo, List<Unidade> unidades, List<ResultadoDaEdicaoDaParede> resultados,
                                          int copias, List<string> avisos, string segunda)
        {
            var lancadas = resultados.Count(resultado => resultado.Erro == null);
            var grupos = unidades.Count(unidade => unidade.Familia != null);
            var texto = $"{lancadas} de {resultados.Count} parede(s) lançada(s) com 1ª + 2ª ({grupos} grupo(s), {copias} cópia(s) replicadas).";
            texto += $"\n1ª fiada: {resultados.Sum(resultado => resultado.BlocosNaPrimeira)} bloco(s), sem contar as cópias.\n{segunda}";
            var foraDoModulo = resultados.Count(resultado => resultado.ForaDoModulo);
            if (foraDoModulo > 0)
                texto += $"\n{foraDoModulo} parede(s) fora do módulo (juntas variáveis), marcadas de vermelho.";
            var comErro = resultados.Where(resultado => resultado.Erro != null).ToList();
            if (comErro.Count > 0)
                texto += "\n\nCOM PROBLEMA\n" + string.Join("\n", comErro.Select(resultado => $"{NomesDasParedes.De(documento, resultado.Parede.Id)}: {resultado.Erro}"));
            var avisosDasParedes = resultados.SelectMany(resultado => resultado.Avisos.Select(aviso => $"{NomesDasParedes.De(documento, resultado.Parede.Id)}: {aviso}"));
            var todos = avisos.Concat(avisosDasParedes).ToList();
            if (todos.Count > 0)
                texto += "\n\nAVISOS\n" + string.Join("\n", todos.Take(40)) + (todos.Count > 40 ? $"\n… e outros {todos.Count - 40}" : "");
            texto += "\n\nPara desfazer tudo: Ctrl+Z (uma vez).";
            TaskDialog.Show(titulo, texto);
        }
    }
}
