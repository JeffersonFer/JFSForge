using System.Diagnostics;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Existentes;
using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Nos;
using JFSForge.Core.PrimeiraFiada.Regras.Amarracao;
using JFSForge.Core.PrimeiraFiada.Regras.QuemPassa;

namespace JFSForge.Core.PrimeiraFiada.Modulacao
{
    /// <summary>2ª fiada de uma linha, calculada sobre a 1ª que já existe no modelo.</summary>
    public sealed class SegundaFiadaDaLinha
    {
        public LinhaDeModulacao Linha { get; }
        public FiadaModulada SegundaFiada { get; }

        /// <summary>Juntas da 1ª fiada existente, na coordenada da linha.</summary>
        public IReadOnlyList<double> JuntasDaPrimeira { get; }

        public double CustoDeAmarracao { get; }
        public IReadOnlyList<string> MotivosDeAmarracao { get; }

        public SegundaFiadaDaLinha(LinhaDeModulacao linha, FiadaModulada segundaFiada, IReadOnlyList<double> juntasDaPrimeira,
                                   double custoDeAmarracao, IReadOnlyList<string> motivosDeAmarracao)
        {
            Linha = linha;
            SegundaFiada = segundaFiada;
            JuntasDaPrimeira = juntasDaPrimeira;
            CustoDeAmarracao = custoDeAmarracao;
            MotivosDeAmarracao = motivosDeAmarracao;
        }
    }

    public sealed class PlanoDaSegundaFiada
    {
        public GrafoDeNos Grafo { get; }
        public IReadOnlyList<SegundaFiadaDaLinha> Linhas { get; }

        /// <summary>Quem passa na 2ª fiada em cada nó (o inverso da 1ª existente).</summary>
        public IReadOnlyDictionary<int, IReadOnlySet<string>> QuemPassa { get; }

        public IReadOnlyList<string> Avisos { get; }
        public TimeSpan Tempo { get; }

        public PlanoDaSegundaFiada(GrafoDeNos grafo, IReadOnlyList<SegundaFiadaDaLinha> linhas,
                                   IReadOnlyDictionary<int, IReadOnlySet<string>> quemPassa, IReadOnlyList<string> avisos, TimeSpan tempo)
        {
            Grafo = grafo;
            Linhas = linhas;
            QuemPassa = quemPassa;
            Avisos = avisos;
            Tempo = tempo;
        }

        /// <summary>Paredes que fecharam com juntas variáveis na 2ª fiada.</summary>
        public IReadOnlyDictionary<string, List<TrechoComJuntaVariavel>> JuntasVariaveisPorParede()
        {
            var porParede = new Dictionary<string, List<TrechoComJuntaVariavel>>();
            foreach (var trecho in Linhas.SelectMany(linha => linha.SegundaFiada.JuntasVariaveis))
            foreach (var paredeId in trecho.Paredes)
            {
                if (!porParede.TryGetValue(paredeId, out var trechos))
                    porParede[paredeId] = trechos = new List<TrechoComJuntaVariavel>();
                trechos.Add(trecho);
            }
            return porParede;
        }
    }

    /// <summary>
    /// Consolidação da 2ª fiada (D13) para paredes que já têm a 1ª no modelo: quem passa na 1ª vem dos blocos existentes,
    /// a 2ª é sempre o inverso, e cada trecho da 2ª escolhe, entre os melhores candidatos, a combinação que amarra melhor
    /// com as juntas reais da 1ª (mesmas regras de modulação e de amarração da previsão).
    /// </summary>
    public static class PlanejadorDaSegundaFiada
    {
        /// <summary>Passadas da escolha dos candidatos da 2ª (troca um trecho de cada vez enquanto o total cair).</summary>
        private const int PassadasDaEscolha = 2;

        /// <param name="eixos">Paredes processadas e vizinhas.</param>
        /// <param name="paredesProcessadas">Paredes que vão receber a 2ª fiada.</param>
        /// <param name="blocosDaPrimeira">Blocos da 1ª fiada existentes (das processadas e das vizinhas).</param>
        public static PlanoDaSegundaFiada Planejar(
            IEnumerable<EixoDeParede> eixos,
            ConfiguracaoPrimeiraFiada configuracao,
            IReadOnlySet<string> paredesProcessadas,
            IReadOnlyList<BlocoExistente> blocosDaPrimeira)
        {
            var cronometro = Stopwatch.StartNew();
            var listaDeEixos = eixos.ToList();
            var paredes = listaDeEixos.ToDictionary(parede => parede.Id);
            var tolerancias = configuracao.Tolerancias;
            var cache = new CacheDeModulacao(configuracao);
            var avisos = new List<string>();

            var grafo = MontadorDeGrafo.Montar(listaDeEixos, tolerancias);
            avisos.AddRange(grafo.Avisos);

            // Quem passa na 1ª: pelos blocos existentes de qualquer parede do nó; sem blocos no nó, pela regra (com aviso).
            var nenhumaProcessada = new HashSet<string>();
            var quemPassaNaPrimeira = new Dictionary<int, IReadOnlySet<string>>();
            foreach (var no in grafo.Nos)
            {
                var pelosBlocos = DecisaoPorBlocosExistentes.QuemPassa(no, paredes, blocosDaPrimeira, nenhumaProcessada, tolerancias);
                var pelaRegra = DecisaoDeQuemPassa.PorRegra(no, paredes, configuracao.QuemPassa);

                if (pelosBlocos == null && pelaRegra.Count > 0 && no.Paredes.Any(paredesProcessadas.Contains))
                    avisos.Add($"Encontro {no.Tipo} em {no.Posicao}: sem 1ª fiada no encontro; a 2ª seguiu a regra.");

                quemPassaNaPrimeira[no.Id] = pelosBlocos ?? pelaRegra;
            }

            IReadOnlySet<string> DecisaoNaSegunda(No no) => InversaoDeQuemPassa.NaSegundaFiada(no, quemPassaNaPrimeira[no.Id]);

            var blocosPorParede = BlocoExistente.PorParede(blocosDaPrimeira, paredes, tolerancias);
            var linhas = new List<SegundaFiadaDaLinha>();

            foreach (var linha in MontadorDeLinhas.Montar(grafo, paredes, tolerancias.EspessuraDoNucleoCm))
            {
                if (!linha.Paredes.Any(paredesProcessadas.Contains))
                    continue;

                var descricao = $"Linha {linha.Id} ({string.Join(", ", linha.Paredes)})";
                var blocos = RegistroDeLinhas.PorEspessura(linha.EspessuraCm, tolerancias.EspessuraDoNucleoCm);
                if (blocos == null)
                {
                    avisos.Add($"{descricao}: espessura de {linha.EspessuraCm:0.#} cm sem linha de blocos; ignorada.");
                    continue;
                }

                var juntasDaPrimeira = JuntasDaPrimeiraExistente(linha, blocos, blocosPorParede);
                if (juntasDaPrimeira.Count == 0 && !linha.Paredes.Any(blocosPorParede.ContainsKey))
                    avisos.Add($"{descricao}: a linha não tem 1ª fiada; a 2ª foi calculada sem amarração com a 1ª.");

                var segmentos = MontadorDeSegmentos.Montar(linha, blocos, paredes, DecisaoNaSegunda, tolerancias, $"{descricao}, fiada 2");
                linhas.Add(EscolherAMelhorAmarracao(linha, segmentos, juntasDaPrimeira, configuracao, cache));
                avisos.AddRange(linhas[^1].SegundaFiada.Avisos);
            }

            var quemPassa = grafo.Nos.ToDictionary(no => no.Id, no => DecisaoNaSegunda(no));
            return new PlanoDaSegundaFiada(grafo, linhas, quemPassa, avisos, cronometro.Elapsed);
        }

        /// <summary>Juntas da 1ª fiada existente ao longo da linha (centro de cada junta, na coordenada da linha).</summary>
        public static IReadOnlyList<double> JuntasDaPrimeiraExistente(
            LinhaDeModulacao linha, LinhaDeBlocos blocos, IReadOnlyDictionary<string, List<BlocoExistente>> blocosPorParede)
        {
            var intervalos = linha.Paredes
                .Where(blocosPorParede.ContainsKey)
                .SelectMany(paredeId => blocosPorParede[paredeId])
                .Select(bloco =>
                {
                    var posicaoDoCentro = (bloco.Centro - linha.Origem).Ponto(linha.Direcao);
                    return (inicio: posicaoDoCentro - bloco.ComprimentoCm / 2, fim: posicaoDoCentro + bloco.ComprimentoCm / 2);
                })
                .OrderBy(intervalo => intervalo.inicio)
                .ToList();

            var juntas = new List<double>();
            for (var indice = 1; indice < intervalos.Count; indice++)
            {
                var espacoEntreElas = intervalos[indice].inicio - intervalos[indice - 1].fim;

                // Mesmo critério de FiadaModulada.Juntas: espaço pequeno é junta; espaço da largura de uma parede é corte.
                if (espacoEntreElas < blocos.EspessuraCm / 2.0)
                    juntas.Add((intervalos[indice].inicio + intervalos[indice - 1].fim) / 2.0);
            }

            return juntas;
        }

        private static SegundaFiadaDaLinha EscolherAMelhorAmarracao(
            LinhaDeModulacao linha, SegmentosDaFiada segmentos, IReadOnlyList<double> juntasDaPrimeira,
            ConfiguracaoPrimeiraFiada configuracao, CacheDeModulacao cache)
        {
            var resultados = ModuladorDeLinha.Resultados(segmentos, configuracao, cache);
            var escolha = resultados.Select(resultado => resultado.Melhores.Count > 0 ? 0 : -1).ToArray();

            (SegundaFiadaDaLinha segundaFiada, double custo) Montar()
            {
                var escolhidos = resultados.Select((resultado, indice) => escolha[indice] >= 0 ? resultado.Melhores[escolha[indice]] : null).ToList();
                var fiada = ModuladorDeLinha.Montar(segmentos, resultados, escolhidos);
                var contexto = new ContextoDeAmarracao(segmentos.Blocos, juntasDaPrimeira, fiada.Juntas(), configuracao);
                var (custoDeAmarracao, motivos) = RegistroDeRegrasDeAmarracao.Avaliar(contexto);
                return (new SegundaFiadaDaLinha(linha, fiada, juntasDaPrimeira, custoDeAmarracao, motivos), fiada.CustoTotal + custoDeAmarracao);
            }

            var melhor = Montar();

            for (var passada = 0; passada < PassadasDaEscolha; passada++)
            {
                var melhorou = false;

                for (var indiceDoSegmento = 0; indiceDoSegmento < resultados.Count; indiceDoSegmento++)
                {
                    var opcoes = resultados[indiceDoSegmento].Melhores.Count;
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

                if (!melhorou)
                    break;
            }

            return melhor.segundaFiada;
        }
    }
}
