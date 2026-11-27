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

    /// <summary>Resultado da modulação de uma fiada numa linha.</summary>
    public sealed class FiadaModulada
    {
        public SegmentosDaFiada Entrada { get; }
        public IReadOnlyList<ResultadoDaModulacao> Resultados { get; }
        public IReadOnlyList<PecaNaLinha> Pecas { get; }
        public double CustoTotal { get; }
        public IReadOnlyList<string> Avisos { get; }

        /// <summary>False se algum segmento ficou sem modulação.</summary>
        public bool Completa => Resultados.All(resultado => resultado.Escolhido != null);

        public FiadaModulada(SegmentosDaFiada entrada, IReadOnlyList<ResultadoDaModulacao> resultados,
                             IReadOnlyList<PecaNaLinha> pecas, double custoTotal, IReadOnlyList<string> avisos)
        {
            Entrada = entrada;
            Resultados = resultados;
            Pecas = pecas;
            CustoTotal = custoTotal;
            Avisos = avisos;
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

                // Espaço pequeno é junta; espaço grande é corte (outra parede atravessando) e não conta como junta.
                if (espacoEntreElas <= Entrada.Blocos.JuntaCm * 3)
                    juntas.Add((pecaAtual.InicioNaLinhaCm + pecaAnterior.FimNaLinhaCm) / 2.0);
            }

            return juntas;
        }
    }

    /// <summary>Modula todos os segmentos de uma fiada e junta as peças (preenchidas + fixas) na coordenada da linha.</summary>
    public static class ModuladorDeLinha
    {
        public static FiadaModulada Modular(SegmentosDaFiada entrada, ConfiguracaoPrimeiraFiada configuracao)
        {
            var resultados = new List<ResultadoDaModulacao>();
            var pecas = new List<PecaNaLinha>();
            var avisos = new List<string>(entrada.Avisos);
            var custoTotal = 0.0;

            foreach (var fixa in entrada.Fixas)
            {
                var centro = fixa.InicioNaLinhaCm + fixa.Peca.ComprimentoCm / 2.0;
                pecas.Add(new PecaNaLinha(fixa.Peca, fixa.InicioNaLinhaCm, entrada.Linha.ParedeEm(centro), fixa: true));
            }

            foreach (var segmentoPosicionado in entrada.Segmentos)
            {
                var resultado = AvaliadorDeModulacao.Modular(segmentoPosicionado.Segmento, configuracao);
                resultados.Add(resultado);
                avisos.AddRange(resultado.Avisos);

                if (resultado.Escolhido == null)
                    continue;

                custoTotal += resultado.Escolhido.CustoTotal;

                foreach (var pecaPosicionada in resultado.Escolhido.Candidato.Posicionadas())
                {
                    var inicio = segmentoPosicionado.InicioNaLinhaCm + pecaPosicionada.InicioCm;
                    var centro = inicio + pecaPosicionada.Peca.ComprimentoCm / 2.0;
                    pecas.Add(new PecaNaLinha(pecaPosicionada.Peca, inicio, entrada.Linha.ParedeEm(centro), fixa: false));
                }
            }

            return new FiadaModulada(entrada, resultados, pecas.OrderBy(peca => peca.InicioNaLinhaCm).ToList(), custoTotal, avisos);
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
                var blocos = RegistroDeLinhas.PorEspessura(linha.EspessuraCm, tolerancias.EspessuraDoNucleoCm);
                var descricao = $"Linha {linha.Id} ({string.Join(", ", linha.Paredes)})";

                if (blocos == null)
                {
                    avisos.Add($"{descricao}: espessura de {linha.EspessuraCm:0.#} cm sem linha de blocos; ignorada.");
                    continue;
                }

                var segmentos = MontadorDeSegmentos.Montar(linha, blocos, paredes, decisaoDeQuemPassa, tolerancias, descricao);
                var fiada = ModuladorDeLinha.Modular(segmentos, configuracao);

                fiadas.Add(fiada);
                avisos.AddRange(fiada.Avisos);
            }

            return new PlanoDaFiada(grafo, linhas, fiadas, avisos);
        }
    }
}
