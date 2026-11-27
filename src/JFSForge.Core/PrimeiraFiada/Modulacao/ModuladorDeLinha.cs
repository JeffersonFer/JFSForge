using JFSForge.Core.PrimeiraFiada.Regras.Preferencias;
using JFSForge.Core.PrimeiraFiada.Regras.QuemPassa;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Geometria;
using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Nos;

namespace JFSForge.Core.PrimeiraFiada.Modulacao
{
    /// <summary>Uma peça final de uma fiada, na coordenada da linha e com a parede dona.</summary>
    public sealed class PecaNaLinha
    {
        public PecaDaLinha Peca { get; }
        public double InicioNaLinhaCm { get; }
        public string ParedeId { get; }

        /// <summary>True se foi colocada pelo montador (ex.: peça de T), e não pelo preenchimento.</summary>
        public bool Fixa { get; }

        public PecaNaLinha(PecaDaLinha peca, double inicioNaLinhaCm, string paredeId, bool fixa)
        {
            Peca = peca;
            InicioNaLinhaCm = inicioNaLinhaCm;
            ParedeId = paredeId;
            Fixa = fixa;
        }

        public double FimNaLinhaCm => InicioNaLinhaCm + Peca.ComprimentoCm;
        public double CentroNaLinhaCm => InicioNaLinhaCm + Peca.ComprimentoCm / 2.0;

        public override string ToString() => $"{Peca.ComprimentoCm}@{InicioNaLinhaCm:0.#} ({ParedeId}){(Fixa ? " fixa" : "")}";
    }

    /// <summary>Trecho que fechou com juntas variáveis (fora do módulo): quais paredes e qual a junta real.</summary>
    public sealed record TrechoComJuntaVariavel(IReadOnlySet<string> Paredes, double JuntaRealCm, int QuantidadeDeJuntas, string Descricao);

    /// <summary>Resultado da modulação de uma fiada numa linha.</summary>
    public sealed class FiadaModulada
    {
        public SegmentosDaFiada Entrada { get; }
        public IReadOnlyList<ResultadoDaModulacao> Resultados { get; }
        public IReadOnlyList<PecaNaLinha> Pecas { get; }
        public double CustoTotal { get; }
        public IReadOnlyList<string> Avisos { get; }

        /// <summary>Trechos que fecharam distribuindo a diferença nas juntas (o Revit pinta essas paredes de vermelho).</summary>
        public IReadOnlyList<TrechoComJuntaVariavel> JuntasVariaveis { get; }

        /// <summary>False se algum segmento ficou sem modulação.</summary>
        public bool Completa => Resultados.All(resultado => resultado.Escolhido != null);

        public FiadaModulada(SegmentosDaFiada entrada, IReadOnlyList<ResultadoDaModulacao> resultados,
                             IReadOnlyList<PecaNaLinha> pecas, double custoTotal, IReadOnlyList<string> avisos,
                             IReadOnlyList<TrechoComJuntaVariavel>? juntasVariaveis = null)
        {
            Entrada = entrada;
            Resultados = resultados;
            Pecas = pecas;
            CustoTotal = custoTotal;
            Avisos = avisos;
            JuntasVariaveis = juntasVariaveis ?? Array.Empty<TrechoComJuntaVariavel>();
        }

        public LinhaDeModulacao Linha => Entrada.Linha;

        /// <summary>Centro da peça em planta.</summary>
        public Vetor2 CentroEmPlanta(PecaNaLinha peca) => Linha.PontoEm(peca.CentroNaLinhaCm);

        /// <summary>Posição das juntas entre peças vizinhas (centro da junta), na coordenada da linha.</summary>
        public IReadOnlyList<double> Juntas()
        {
            var pecasEmOrdem = Pecas.OrderBy(peca => peca.InicioNaLinhaCm).ToList();
            var juntas = new List<double>();

            for (var indice = 1; indice < pecasEmOrdem.Count; indice++)
            {
                var pecaAnterior = pecasEmOrdem[indice - 1];
                var pecaAtual = pecasEmOrdem[indice];
                var espacoEntreElas = pecaAtual.InicioNaLinhaCm - pecaAnterior.FimNaLinhaCm;

                // Espaço pequeno é junta (inclusive junta variável, até alguns cm); espaço da largura de uma parede é corte
                // (outra parede atravessando) e não conta como junta.
                if (espacoEntreElas < Entrada.Blocos.EspessuraCm / 2.0)
                    juntas.Add((pecaAtual.InicioNaLinhaCm + pecaAnterior.FimNaLinhaCm) / 2.0);
            }

            // Aberturas (D17): junta dentro de um vão que corta a fiada (ou no próprio batente) some no recorte.
            var vaosQueCortam = VaosQueCortamAFiadaNaLinha();
            if (vaosQueCortam.Count == 0)
                return juntas;

            var junta = Entrada.Blocos.JuntaCm;
            return juntas.Where(posicao => !vaosQueCortam.Any(vao => posicao >= vao.inicio - junta && posicao <= vao.fim + junta)).ToList();
        }

        /// <summary>Vãos que cortam esta fiada, na coordenada da linha.</summary>
        private List<(double inicio, double fim)> VaosQueCortamAFiadaNaLinha()
            => Entrada.Segmentos
                .SelectMany(posicionado => posicionado.Segmento.Vaos
                    .Where(vao => vao.CortaAFiada)
                    .Select(vao => (inicio: posicionado.InicioNaLinhaCm + vao.InicioCm, fim: posicionado.InicioNaLinhaCm + vao.FimCm)))
                .ToList();
    }

    /// <summary>Modula todos os segmentos de uma fiada e junta as peças (preenchidas + fixas) na coordenada da linha.</summary>
    public static class ModuladorDeLinha
    {
        /// <summary>
        /// Custo de um segmento que nenhuma combinação de peças fecha. Sem isso o trecho falho custava zero e a otimização
        /// de quem passa podia preferir decisões que quebram a modulação (teste no Revit com paredes fora do módulo).
        /// Bem acima de qualquer regra (junta a prumo = 10000 por junta), para que fechar a modulação venha sempre primeiro.
        /// </summary>
        public const double CustoDeSegmentoSemModulacao = 1_000_000;

        /// <summary>Modula cada segmento e fica com o melhor candidato de cada um.</summary>
        public static FiadaModulada Modular(SegmentosDaFiada entrada, ConfiguracaoPrimeiraFiada configuracao, CacheDeModulacao? cache = null)
        {
            var resultados = Resultados(entrada, configuracao, cache);
            return Montar(entrada, resultados, resultados.Select(resultado => resultado.Escolhido).ToList());
        }

        /// <summary>Resultado da modulação de cada segmento da fiada (na ordem dos segmentos).</summary>
        public static IReadOnlyList<ResultadoDaModulacao> Resultados(SegmentosDaFiada entrada, ConfiguracaoPrimeiraFiada configuracao, CacheDeModulacao? cache = null)
            => entrada.Segmentos
                .Select(segmentoPosicionado => cache != null
                    ? cache.Modular(segmentoPosicionado.Segmento)
                    : AvaliadorDeModulacao.Modular(segmentoPosicionado.Segmento, configuracao))
                .ToList();

        /// <summary>
        /// Junta as peças fixas e os candidatos escolhidos para cada segmento (um por segmento, na mesma ordem; null = segmento sem modulação).
        /// Permite escolher outro candidato que não o melhor do segmento (escolha conjunta das duas fiadas, etapa 4).
        /// </summary>
        public static FiadaModulada Montar(SegmentosDaFiada entrada, IReadOnlyList<ResultadoDaModulacao> resultados, IReadOnlyList<CandidatoAvaliado?> escolhidos)
        {
            var pecas = new List<PecaNaLinha>();
            var avisos = new List<string>(entrada.Avisos);
            var juntasVariaveis = new List<TrechoComJuntaVariavel>();
            var custoTotal = 0.0;

            foreach (var fixa in entrada.Fixas)
            {
                var centro = fixa.InicioNaLinhaCm + fixa.Peca.ComprimentoCm / 2.0;
                pecas.Add(new PecaNaLinha(fixa.Peca, fixa.InicioNaLinhaCm, entrada.Linha.ParedeEm(centro), fixa: true));
            }

            for (var indice = 0; indice < entrada.Segmentos.Count; indice++)
            {
                var segmentoPosicionado = entrada.Segmentos[indice];
                var escolhido = escolhidos[indice];
                avisos.AddRange(resultados[indice].Avisos);

                if (escolhido == null)
                {
                    custoTotal += CustoDeSegmentoSemModulacao;
                    continue;
                }

                custoTotal += escolhido.CustoTotal;
                avisos.AddRange(CustoDasPecasNoTrecho.Avisos(escolhido.Candidato).Select(aviso => $"{segmentoPosicionado.Segmento.Descricao}: {aviso}."));
                avisos.AddRange(escolhido.Parcelas
                    .Where(parcela => parcela.RegraId == PecaNoBatente.IdDaRegra && parcela.Motivo != null)
                    .Select(parcela => $"{segmentoPosicionado.Segmento.Descricao}: batente fora da regra — {parcela.Motivo}."));

                var paredesDoTrecho = new HashSet<string>();
                foreach (var pecaPosicionada in escolhido.Candidato.Posicionadas())
                {
                    var inicio = segmentoPosicionado.InicioNaLinhaCm + pecaPosicionada.InicioCm;
                    var centro = inicio + pecaPosicionada.Peca.ComprimentoCm / 2.0;
                    var paredeId = entrada.Linha.ParedeEm(centro);
                    paredesDoTrecho.Add(paredeId);
                    pecas.Add(new PecaNaLinha(pecaPosicionada.Peca, inicio, paredeId, fixa: false));
                }

                var candidato = escolhido.Candidato;
                if (candidato.TemJuntasVariaveis)
                {
                    var descricao = segmentoPosicionado.Segmento.Descricao;
                    juntasVariaveis.Add(new TrechoComJuntaVariavel(paredesDoTrecho, candidato.JuntaRealCm, candidato.QuantidadeDeJuntasVariaveis, descricao));
                    avisos.Add($"{descricao}: fora do módulo — {candidato.QuantidadeDeJuntasVariaveis} junta(s) de {candidato.JuntaRealCm:0.##} cm.");
                }
            }

            return new FiadaModulada(entrada, resultados, pecas.OrderBy(peca => peca.InicioNaLinhaCm).ToList(), custoTotal, avisos, juntasVariaveis);
        }
    }

    /// <summary>Planejamento da 1ª fiada de um conjunto de paredes, de ponta a ponta no Core.</summary>
    public sealed class PlanoDaFiada
    {
        public GrafoDeNos Grafo { get; }
        public IReadOnlyList<LinhaDeModulacao> Linhas { get; }
        public IReadOnlyList<FiadaModulada> Fiadas { get; }
        public IReadOnlyList<string> Avisos { get; }

        public PlanoDaFiada(GrafoDeNos grafo, IReadOnlyList<LinhaDeModulacao> linhas, IReadOnlyList<FiadaModulada> fiadas, IReadOnlyList<string> avisos)
        {
            Grafo = grafo;
            Linhas = linhas;
            Fiadas = fiadas;
            Avisos = avisos;
        }

        public IEnumerable<PecaNaLinha> PecasDaParede(string paredeId) => Fiadas.SelectMany(fiada => fiada.Pecas).Where(peca => peca.ParedeId == paredeId);
    }

    public static class PlanejadorDaPrimeiraFiada
    {
        /// <summary>
        /// Grafo → linhas de modulação → segmentos (pela decisão de quem passa) → modulação.
        /// </summary>
        /// <param name="quemPassa">Decisão por nó; se null, usa a regra configurada (<see cref="DecisaoDeQuemPassa.PorRegra"/>).</param>
        public static PlanoDaFiada Planejar(
            IEnumerable<EixoDeParede> eixos,
            ConfiguracaoPrimeiraFiada configuracao,
            Func<No, IReadOnlySet<string>>? quemPassa = null)
        {
            var listaDeEixos = eixos.ToList();
            var paredes = listaDeEixos.ToDictionary(parede => parede.Id);
            var tolerancias = configuracao.Tolerancias;

            var grafo = MontadorDeGrafo.Montar(listaDeEixos, tolerancias);
            var linhas = MontadorDeLinhas.Montar(grafo, paredes, tolerancias.EspessuraDoNucleoCm);
            var decisaoDeQuemPassa = quemPassa ?? (no => DecisaoDeQuemPassa.PorRegra(no, paredes, configuracao.QuemPassa));

            var avisos = new List<string>(grafo.Avisos);
            var fiadas = new List<FiadaModulada>();

            foreach (var linha in linhas)
            {
                var blocos = configuracao.LinhaPorEspessura(linha.EspessuraCm);
                var descricao = $"Linha {linha.Id} ({string.Join(", ", linha.Paredes)})";

                if (blocos == null)
                {
                    avisos.Add($"{descricao}: espessura de {linha.EspessuraCm:0.#} cm sem linha de blocos; ignorada.");
                    continue;
                }

                var segmentos = MontadorDeSegmentos.Montar(linha, blocos, paredes, decisaoDeQuemPassa, configuracao, descricao);
                var fiada = ModuladorDeLinha.Modular(segmentos, configuracao);

                fiadas.Add(fiada);
                avisos.AddRange(fiada.Avisos);
            }

            return new PlanoDaFiada(grafo, linhas, fiadas, avisos);
        }
    }
}
