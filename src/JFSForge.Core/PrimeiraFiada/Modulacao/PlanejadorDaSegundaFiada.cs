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

        /// <summary>Para que lado a 2ª foi defasada em cada trecho (D18): "→" para o fim da linha, "←" para o início.</summary>
        public IReadOnlyList<string> Lados { get; }

        public SegundaFiadaDaLinha(LinhaDeModulacao linha, FiadaModulada segundaFiada, IReadOnlyList<double> juntasDaPrimeira,
                                   double custoDeAmarracao, IReadOnlyList<string> motivosDeAmarracao, IReadOnlyList<string>? lados = null)
        {
            Lados = lados ?? Array.Empty<string>();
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
    /// Consolidação da 2ª fiada para paredes que já têm a 1ª no modelo: quem passa na 1ª vem dos blocos existentes, a 2ª é
    /// sempre o inverso, e a 2ª é a 1ª do modelo defasada (D18) para o lado que custa menos (regras + amarração com as
    /// juntas reais da 1ª) — a mesma função da previsão.
    /// </summary>
    public static class PlanejadorDaSegundaFiada
    {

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
                var blocos = configuracao.LinhaPorEspessura(linha.EspessuraCm);
                if (blocos == null)
                {
                    avisos.Add($"{descricao}: espessura de {linha.EspessuraCm:0.#} cm sem linha de blocos; ignorada.");
                    continue;
                }

                var juntasDaPrimeira = JuntasDaPrimeiraExistente(linha, blocos, blocosPorParede);
                if (juntasDaPrimeira.Count == 0 && !linha.Paredes.Any(blocosPorParede.ContainsKey))
                    avisos.Add($"{descricao}: a linha não tem 1ª fiada; a 2ª foi calculada sem amarração com a 1ª.");

                var segmentos = MontadorDeSegmentos.Montar(linha, blocos, paredes, DecisaoNaSegunda, configuracao, $"{descricao}, fiada 2", numeroDaFiada: 2, cache: cache);
                var pecasDaPrimeira = PecasDaPrimeiraExistente(linha, blocos, blocosPorParede);
                linhas.Add(Defasar(linha, segmentos, pecasDaPrimeira, juntasDaPrimeira, configuracao, cache));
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

        /// <summary>
        /// Peças da 1ª fiada existente ao longo da linha (D18): blocos alinhados com a linha, com o comprimento de uma peça da
        /// linha (o recorte do compatibilizador já deixa peças do catálogo).
        /// </summary>
        public static IReadOnlyList<PecaDaPrimeira> PecasDaPrimeiraExistente(
            LinhaDeModulacao linha, LinhaDeBlocos blocos, IReadOnlyDictionary<string, List<BlocoExistente>> blocosPorParede)
            => linha.Paredes
                .Where(blocosPorParede.ContainsKey)
                .SelectMany(paredeId => blocosPorParede[paredeId])
                .Where(bloco => Math.Abs(bloco.Direcao.Ponto(linha.Direcao)) > 0.9)
                .Select(bloco =>
                {
                    var peca = blocos.Pecas.FirstOrDefault(peca => Math.Abs(peca.ComprimentoCm - bloco.ComprimentoCm) < 0.5);
                    var inicio = (bloco.Centro - linha.Origem).Ponto(linha.Direcao) - bloco.ComprimentoCm / 2;
                    return (peca, inicio);
                })
                .Where(item => item.peca != null)
                .Select(item => new PecaDaPrimeira(item.inicio, item.peca!))
                .OrderBy(peca => peca.InicioNaLinhaCm)
                .ToList();

        /// <summary>A 2ª é a 1ª do modelo defasada (D18), para o lado (por trecho ou parede inteira) que custa menos.</summary>
        private static SegundaFiadaDaLinha Defasar(
            LinhaDeModulacao linha, SegmentosDaFiada segmentos, IReadOnlyList<PecaDaPrimeira> pecasDaPrimeira, IReadOnlyList<double> juntasDaPrimeira,
            ConfiguracaoPrimeiraFiada configuracao, CacheDeModulacao cache)
        {
            var escolhida = new EscolhaDaSegundaDefasada(segmentos, configuracao, cache).Escolher(pecasDaPrimeira, juntasDaPrimeira);
            return new SegundaFiadaDaLinha(linha, escolhida.Fiada, juntasDaPrimeira, escolhida.CustoDeAmarracao, escolhida.MotivosDeAmarracao, escolhida.Lados);
        }
    }
}
