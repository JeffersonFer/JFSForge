using System.Diagnostics;
using JFSForge.Core.PrimeiraFiada.Regras.QuemPassa;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Nos;
using JFSForge.Core.PrimeiraFiada.Regras.Amarracao;

namespace JFSForge.Core.PrimeiraFiada.Modulacao
{
    /// <summary>Uma linha com a 1ª fiada escolhida e a 2ª fiada prevista, e a amarração entre elas.</summary>
    public sealed class LinhaPlanejada
    {
        public LinhaDeModulacao Linha { get; }
        public FiadaModulada PrimeiraFiada { get; }

        /// <summary>2ª fiada prevista: só serve para avaliar a 1ª; não é criada no modelo (D13).</summary>
        public FiadaModulada SegundaFiadaPrevista { get; }

        public double CustoDeAmarracao { get; }
        public IReadOnlyList<string> MotivosDeAmarracao { get; }

        public LinhaPlanejada(LinhaDeModulacao linha, FiadaModulada primeiraFiada, FiadaModulada segundaFiadaPrevista,
                              double custoDeAmarracao, IReadOnlyList<string> motivosDeAmarracao)
        {
            Linha = linha;
            PrimeiraFiada = primeiraFiada;
            SegundaFiadaPrevista = segundaFiadaPrevista;
            CustoDeAmarracao = custoDeAmarracao;
            MotivosDeAmarracao = motivosDeAmarracao;
        }

        public double CustoTotal => PrimeiraFiada.CustoTotal + SegundaFiadaPrevista.CustoTotal + CustoDeAmarracao;
    }

    /// <summary>Um encontro em que a otimização escolheu diferente da regra configurada (D15).</summary>
    public sealed class DesvioDaRegra
    {
        public No No { get; }
        public IReadOnlySet<string> PelaRegra { get; }
        public IReadOnlySet<string> Escolhido { get; }

        /// <summary>Ganho marginal: quanto o custo total subiria se só este encontro voltasse para a regra.</summary>
        public double Ganho { get; }

        public DesvioDaRegra(No no, IReadOnlySet<string> pelaRegra, IReadOnlySet<string> escolhido, double ganho)
        {
            No = no;
            PelaRegra = pelaRegra;
            Escolhido = escolhido;
            Ganho = ganho;
        }

        public override string ToString()
            => $"{No.Tipo} em {No.Posicao}: regra '{string.Join("+", PelaRegra)} passa'; escolhido '{string.Join("+", Escolhido)} passa' (ganho {Ganho:0.#})";
    }

    /// <summary>Resultado completo do planejamento da 1ª fiada, com a 2ª prevista e a decisão de cada encontro.</summary>
    public sealed class PlanoDaPrimeiraFiada
    {
        public GrafoDeNos Grafo { get; }
        public IReadOnlyList<LinhaPlanejada> Linhas { get; }

        /// <summary>Quem passa na 1ª fiada em cada nó (Id do nó → paredes).</summary>
        public IReadOnlyDictionary<int, IReadOnlySet<string>> QuemPassa { get; }

        public IReadOnlyList<DesvioDaRegra> Desvios { get; }
        public IReadOnlyList<string> Avisos { get; }

        public double CustoTotal { get; }
        /// <summary>Custo seguindo a regra: L e cruz pela convenção (D9), T pelo melhor encaixe.</summary>
        public double CustoPelaRegra { get; }
        public int CombinacoesAvaliadas { get; }
        public TimeSpan Tempo { get; }

        public PlanoDaPrimeiraFiada(GrafoDeNos grafo, IReadOnlyList<LinhaPlanejada> linhas, IReadOnlyDictionary<int, IReadOnlySet<string>> quemPassa,
                                    IReadOnlyList<DesvioDaRegra> desvios, IReadOnlyList<string> avisos, double custoTotal, double custoPelaRegra,
                                    int combinacoesAvaliadas, TimeSpan tempo)
        {
            Grafo = grafo;
            Linhas = linhas;
            QuemPassa = quemPassa;
            Desvios = desvios;
            Avisos = avisos;
            CustoTotal = custoTotal;
            CustoPelaRegra = custoPelaRegra;
            CombinacoesAvaliadas = combinacoesAvaliadas;
            Tempo = tempo;
        }

        /// <summary>Peças da 1ª fiada que pertencem à parede.</summary>
        public IEnumerable<PecaNaLinha> PecasDaParede(string paredeId)
            => Linhas.SelectMany(linha => linha.PrimeiraFiada.Pecas).Where(peca => peca.ParedeId == paredeId);

        public LinhaPlanejada LinhaDaParede(string paredeId) => Linhas.First(linha => linha.Linha.Paredes.Contains(paredeId));

        /// <summary>
        /// Paredes que fecharam com juntas variáveis (fora do módulo), na 1ª fiada ou na 2ª prevista, com os trechos de cada uma.
        /// </summary>
        public IReadOnlyDictionary<string, List<TrechoComJuntaVariavel>> JuntasVariaveisPorParede()
        {
            var porParede = new Dictionary<string, List<TrechoComJuntaVariavel>>();

            foreach (var linha in Linhas)
            foreach (var trecho in linha.PrimeiraFiada.JuntasVariaveis.Concat(linha.SegundaFiadaPrevista.JuntasVariaveis))
            foreach (var paredeId in trecho.Paredes)
            {
                if (!porParede.TryGetValue(paredeId, out var trechosDaParede))
                    porParede[paredeId] = trechosDaParede = new List<TrechoComJuntaVariavel>();
                trechosDaParede.Add(trecho);
            }

            return porParede;
        }
    }

    /// <summary>
    /// Planejamento da 1ª fiada com a 2ª fiada prevista (D13) e a otimização de quem passa nos encontros livres (D15).
    /// </summary>
    public static class PlanejadorComPrevisao
    {
        /// <summary>Acima deste número de encontros livres, testa só a regra e uma inversão de cada vez.</summary>
        public const int MaximoDeEncontrosLivresParaTestarTodasAsCombinacoes = 10;

        /// <summary>Passadas da escolha conjunta dos candidatos das duas fiadas.</summary>
        private const int PassadasDaEscolhaConjunta = 2;

        /// <param name="eixos">Paredes processadas e vizinhas.</param>
        /// <param name="paredesProcessadas">Ids das paredes que vão receber blocos; null = todas.</param>
        /// <param name="decisoesFixas">Quem passa num nó já decidido por blocos existentes; null para encontros livres.</param>
        public static PlanoDaPrimeiraFiada Planejar(
            IEnumerable<EixoDeParede> eixos,
            ConfiguracaoPrimeiraFiada configuracao,
            IReadOnlySet<string>? paredesProcessadas = null,
            Func<No, IReadOnlySet<string>?>? decisoesFixas = null)
        {
            var cronometro = Stopwatch.StartNew();
            var listaDeEixos = eixos.ToList();
            var paredes = listaDeEixos.ToDictionary(parede => parede.Id);
            var processadas = paredesProcessadas ?? new HashSet<string>(paredes.Keys);
            var tolerancias = configuracao.Tolerancias;
            var cache = new CacheDeModulacao(configuracao);
            var avisos = new List<string>();

            var grafo = MontadorDeGrafo.Montar(listaDeEixos, tolerancias);
            avisos.AddRange(grafo.Avisos);

            var linhasRelevantes = new List<(LinhaDeModulacao linha, LinhaDeBlocos blocos, string descricao)>();
            foreach (var linha in MontadorDeLinhas.Montar(grafo, paredes, tolerancias.EspessuraDoNucleoCm))
            {
                if (!linha.Paredes.Any(processadas.Contains))
                    continue;

                var descricao = $"Linha {linha.Id} ({string.Join(", ", linha.Paredes)})";
                var blocos = RegistroDeLinhas.PorEspessura(linha.EspessuraCm, tolerancias.EspessuraDoNucleoCm);

                if (blocos == null)
                {
                    avisos.Add($"{descricao}: espessura de {linha.EspessuraCm:0.#} cm sem linha de blocos; ignorada.");
                    continue;
                }

                linhasRelevantes.Add((linha, blocos, descricao));
            }

            // Decisão pela regra e encontros livres (podem ser invertidos pela otimização).
            var pelaRegra = grafo.Nos.ToDictionary(no => no.Id, no => DecisaoDeQuemPassa.PorRegra(no, paredes, configuracao.QuemPassa));
            var fixas = grafo.Nos.ToDictionary(no => no.Id, no => decisoesFixas?.Invoke(no));

            var encontrosLivres = grafo.Nos
                .Where(no => fixas[no.Id] == null
                          && pelaRegra[no.Id].Count > 0
                          && no.Paredes.Any(processadas.Contains))
                .ToList();

            Func<No, IReadOnlySet<string>> DecisaoDaCombinacao(IReadOnlySet<int> encontrosInvertidos)
                => no => fixas[no.Id]
                      ?? (encontrosInvertidos.Contains(no.Id)
                          ? InversaoDeQuemPassa.NaSegundaFiada(no, pelaRegra[no.Id])
                          : pelaRegra[no.Id]);

            // Uma linha só depende das decisões dos nós por onde ela passa: guarda o resultado por essa combinação.
            var linhasJaPlanejadas = new Dictionary<string, LinhaPlanejada>();

            static IEnumerable<No> NosDaLinha(LinhaDeModulacao linha)
                => new[] { linha.NoInicial, linha.NoFinal }.Concat(linha.NosInternos().Select(interno => interno.no));

            (IReadOnlyList<LinhaPlanejada> linhas, double custo, List<string> avisosDaCombinacao) Avaliar(IReadOnlySet<int> encontrosInvertidos)
            {
                var decisaoNaPrimeira = DecisaoDaCombinacao(encontrosInvertidos);
                IReadOnlySet<string> DecisaoNaSegunda(No no) => InversaoDeQuemPassa.NaSegundaFiada(no, decisaoNaPrimeira(no));

                var linhasPlanejadas = new List<LinhaPlanejada>();
                var avisosDaCombinacao = new List<string>();

                foreach (var (linha, blocos, descricao) in linhasRelevantes)
                {
                    var chaveDaLinha = $"{linha.Id}|" + string.Join(";", NosDaLinha(linha)
                        .Select(no => $"{no.Id}:{string.Join(",", decisaoNaPrimeira(no).OrderBy(paredeId => paredeId, StringComparer.Ordinal))}"));

                    if (!linhasJaPlanejadas.TryGetValue(chaveDaLinha, out var linhaPlanejada))
                    {
                        var segmentosDaPrimeira = MontadorDeSegmentos.Montar(linha, blocos, paredes, decisaoNaPrimeira, tolerancias, $"{descricao}, fiada 1");
                        var segmentosDaSegunda = MontadorDeSegmentos.Montar(linha, blocos, paredes, DecisaoNaSegunda, tolerancias, $"{descricao}, fiada 2");

                        linhaPlanejada = EscolherJuntas(segmentosDaPrimeira, segmentosDaSegunda, configuracao, cache);
                        linhasJaPlanejadas[chaveDaLinha] = linhaPlanejada;
                    }

                    linhasPlanejadas.Add(linhaPlanejada);

                    avisosDaCombinacao.AddRange(linhaPlanejada.PrimeiraFiada.Avisos);
                    if (linhaPlanejada.MotivosDeAmarracao.Count > 0)
                        avisosDaCombinacao.Add($"{descricao}: {string.Join("; ", linhaPlanejada.MotivosDeAmarracao)} (com a 2ª fiada prevista).");
                }

                return (linhasPlanejadas, linhasPlanejadas.Sum(linhaPlanejada => linhaPlanejada.CustoTotal), avisosDaCombinacao);
            }

            // T: decidido pelo encaixe em qualquer modo (a inversão do T não é desvio, é a própria regra).
            // L e cruz: regra + otimização conforme o modo (D15).
            var modo = configuracao.Otimizacao.Modo;
            var idsDosT = encontrosLivres.Where(DecisaoDeQuemPassa.DecidePeloEncaixe).Select(no => no.Id).ToHashSet();
            var encontrosQueVariam = modo == ModoDeOtimizacao.SoRegra
                ? encontrosLivres.Where(no => idsDosT.Contains(no.Id)).ToList()
                : encontrosLivres;

            // Combinações a testar.
            var combinacoes = new List<HashSet<int>> { new() };

            if (encontrosQueVariam.Count <= MaximoDeEncontrosLivresParaTestarTodasAsCombinacoes)
            {
                for (var mascara = 1; mascara < (1 << encontrosQueVariam.Count); mascara++)
                {
                    var invertidos = new HashSet<int>();
                    for (var posicao = 0; posicao < encontrosQueVariam.Count; posicao++)
                        if ((mascara & (1 << posicao)) != 0)
                            invertidos.Add(encontrosQueVariam[posicao].Id);
                    combinacoes.Add(invertidos);
                }
            }
            else
            {
                avisos.Add($"{encontrosQueVariam.Count} encontros livres: testada só a inversão de um encontro de cada vez.");
                combinacoes.AddRange(encontrosQueVariam.Select(no => new HashSet<int> { no.Id }));
            }

            static string ChaveDaCombinacao(IEnumerable<int> encontrosInvertidos) => string.Join(",", encontrosInvertidos.OrderBy(noId => noId));
            var custoPorCombinacao = new Dictionary<string, double>();
            bool SoMexeNosT(HashSet<int> combinacao) => combinacao.All(idsDosT.Contains);

            // "Pela regra" = L e cruz pela regra, T pelo melhor encaixe. "Melhor" = menor custo entre todas.
            HashSet<int> combinacaoPelaRegra = combinacoes[0];
            HashSet<int> melhorCombinacao = combinacoes[0];
            var custoPelaRegra = double.MaxValue;
            var menorCustoDeTodas = double.MaxValue;

            foreach (var combinacao in combinacoes)
            {
                var custo = Avaliar(combinacao).custo;
                custoPorCombinacao[ChaveDaCombinacao(combinacao)] = custo;

                if (SoMexeNosT(combinacao) && custo < custoPelaRegra - 1e-9)
                {
                    custoPelaRegra = custo;
                    combinacaoPelaRegra = combinacao;
                }

                if (custo < menorCustoDeTodas - 1e-9)
                {
                    menorCustoDeTodas = custo;
                    melhorCombinacao = combinacao;
                }
            }

            var avaliacaoPelaRegra = Avaliar(combinacaoPelaRegra);
            if (modo == ModoDeOtimizacao.SoRegra)
                melhorCombinacao = combinacaoPelaRegra;
            var melhorAvaliacao = Avaliar(melhorCombinacao);

            // Ganho marginal de um desvio: quanto o custo sobe se só aquele encontro voltar para a regra.
            double GanhoMarginal(HashSet<int> combinacao, double custoDaCombinacao, int noId)
            {
                var semEsteDesvio = new HashSet<int>(combinacao);
                semEsteDesvio.Remove(noId);
                return Avaliar(semEsteDesvio).custo - custoDaCombinacao;
            }

            // Modo com limiar (D15), só para L e cruz. Uma combinação com desvios só vale se:
            //   - ganha da regra (T pelo encaixe) por mais que o limiar, e
            //   - cada desvio de L/cruz dela, sozinho, ganha mais que o limiar (voltar só ele para a regra encarece mais que o limiar).
            // Entre as que valem, fica a de menor custo; se nenhuma vale, segue a regra.
            var limiar = configuracao.Otimizacao.Limiar;
            var todasAsCombinacoesTestadas = encontrosQueVariam.Count <= MaximoDeEncontrosLivresParaTestarTodasAsCombinacoes;

            if (modo == ModoDeOtimizacao.ComLimiar && todasAsCombinacoesTestadas)
            {
                melhorCombinacao = combinacaoPelaRegra;
                var menorCusto = custoPelaRegra;

                foreach (var combinacao in combinacoes.Where(combinacao => !SoMexeNosT(combinacao)))
                {
                    var custo = custoPorCombinacao[ChaveDaCombinacao(combinacao)];
                    if (custo >= menorCusto - 1e-9 || custoPelaRegra - custo <= limiar)
                        continue;

                    var cadaDesvioCompensa = combinacao.Where(noId => !idsDosT.Contains(noId)).All(noId =>
                        custoPorCombinacao[ChaveDaCombinacao(combinacao.Where(outroNoId => outroNoId != noId))] - custo > limiar);

                    if (cadaDesvioCompensa)
                    {
                        melhorCombinacao = combinacao;
                        menorCusto = custo;
                    }
                }

                melhorAvaliacao = Avaliar(melhorCombinacao);
            }
            else if (modo == ModoDeOtimizacao.ComLimiar)
            {
                // Muitos encontros (só inversões isoladas foram testadas): desfaz os desvios de L/cruz mais fracos um a um.
                while (melhorCombinacao.Any(noId => !idsDosT.Contains(noId)))
                {
                    var combinacaoAtual = new HashSet<int>(melhorCombinacao);
                    var custoAtual = melhorAvaliacao.custo;

                    var desvioMaisFraco = combinacaoAtual
                        .Where(noId => !idsDosT.Contains(noId))
                        .Select(noId => (noId, ganho: GanhoMarginal(combinacaoAtual, custoAtual, noId)))
                        .OrderBy(item => item.ganho)
                        .First();

                    if (desvioMaisFraco.ganho > limiar)
                        break;

                    combinacaoAtual.Remove(desvioMaisFraco.noId);
                    melhorCombinacao = combinacaoAtual;
                    melhorAvaliacao = Avaliar(combinacaoAtual);
                }

                // O conjunto também precisa ganhar da regra pelo limiar.
                if (!SoMexeNosT(melhorCombinacao) && custoPelaRegra - melhorAvaliacao.custo <= limiar)
                {
                    melhorCombinacao = combinacaoPelaRegra;
                    melhorAvaliacao = avaliacaoPelaRegra;
                }
            }

            var combinacaoFinal = new HashSet<int>(melhorCombinacao);
            var decisaoFinal = DecisaoDaCombinacao(combinacaoFinal);
            var quemPassa = grafo.Nos.ToDictionary(no => no.Id, no => decisaoFinal(no));
            var desvios = encontrosLivres
                .Where(no => combinacaoFinal.Contains(no.Id) && !idsDosT.Contains(no.Id))
                .Select(no => new DesvioDaRegra(no, pelaRegra[no.Id], quemPassa[no.Id],
                                                GanhoMarginal(combinacaoFinal, melhorAvaliacao.custo, no.Id)))
                .ToList();

            avisos.AddRange(melhorAvaliacao.avisosDaCombinacao);

            return new PlanoDaPrimeiraFiada(grafo, melhorAvaliacao.linhas, quemPassa, desvios, avisos,
                                            melhorAvaliacao.custo, avaliacaoPelaRegra.custo, combinacoes.Count, cronometro.Elapsed);
        }

        /// <summary>
        /// Escolhe, entre os melhores candidatos de cada segmento, a combinação das duas fiadas de menor custo total
        /// (custo da 1ª + custo da 2ª + amarração entre elas). Busca simples: troca um segmento de cada vez e
        /// mantém a troca se o total cair; repete algumas passadas.
        /// </summary>
        private static LinhaPlanejada EscolherJuntas(SegmentosDaFiada segmentosDaPrimeira, SegmentosDaFiada segmentosDaSegunda,
                                                     ConfiguracaoPrimeiraFiada configuracao, CacheDeModulacao cache)
        {
            var resultadosDaPrimeira = ModuladorDeLinha.Resultados(segmentosDaPrimeira, configuracao, cache);
            var resultadosDaSegunda = ModuladorDeLinha.Resultados(segmentosDaSegunda, configuracao, cache);

            var escolhaDaPrimeira = resultadosDaPrimeira.Select(resultado => resultado.Melhores.Count > 0 ? 0 : -1).ToArray();
            var escolhaDaSegunda = resultadosDaSegunda.Select(resultado => resultado.Melhores.Count > 0 ? 0 : -1).ToArray();

            (LinhaPlanejada linhaPlanejada, double custo) Montar()
            {
                var primeira = ModuladorDeLinha.Montar(segmentosDaPrimeira, resultadosDaPrimeira, Escolhidos(resultadosDaPrimeira, escolhaDaPrimeira));
                var segunda = ModuladorDeLinha.Montar(segmentosDaSegunda, resultadosDaSegunda, Escolhidos(resultadosDaSegunda, escolhaDaSegunda));

                var contexto = new ContextoDeAmarracao(segmentosDaPrimeira.Blocos, primeira.Juntas(), segunda.Juntas(), configuracao);
                var (custoDeAmarracao, motivos) = RegistroDeRegrasDeAmarracao.Avaliar(contexto);

                var linhaPlanejada = new LinhaPlanejada(segmentosDaPrimeira.Linha, primeira, segunda, custoDeAmarracao, motivos);
                return (linhaPlanejada, linhaPlanejada.CustoTotal);
            }

            var melhor = Montar();

            for (var passada = 0; passada < PassadasDaEscolhaConjunta; passada++)
            {
                var melhorou = false;

                foreach (var (resultados, escolha) in new[] { (resultadosDaPrimeira, escolhaDaPrimeira), (resultadosDaSegunda, escolhaDaSegunda) })
                {
                    for (var indiceDoSegmento = 0; indiceDoSegmento < resultados.Count; indiceDoSegmento++)
                    {
                        var opcoes = resultados[indiceDoSegmento].Melhores.Count;
                        if (opcoes <= 1)
                            continue;

                        var escolhaAtual = escolha[indiceDoSegmento];

                        for (var opcao = 0; opcao < opcoes; opcao++)
                        {
                            if (opcao == escolhaAtual)
                                continue;

                            escolha[indiceDoSegmento] = opcao;
                            var tentativa = Montar();

                            if (tentativa.custo < melhor.custo - 1e-9)
                            {
                                melhor = tentativa;
                                escolhaAtual = opcao;
                                melhorou = true;
                            }
                        }

                        escolha[indiceDoSegmento] = escolhaAtual;
                    }
                }

                if (!melhorou)
                    break;
            }

            return melhor.linhaPlanejada;
        }

        private static IReadOnlyList<CandidatoAvaliado?> Escolhidos(IReadOnlyList<ResultadoDaModulacao> resultados, int[] escolha)
            => resultados.Select((resultado, indice) => escolha[indice] >= 0 ? resultado.Melhores[escolha[indice]] : null).ToList();
    }
}
