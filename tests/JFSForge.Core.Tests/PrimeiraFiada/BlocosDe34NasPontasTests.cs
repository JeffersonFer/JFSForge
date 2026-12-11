using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Geometria;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using JFSForge.Core.PrimeiraFiada.Nos;
using Xunit;
using Xunit.Abstractions;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>
    /// Sem aberturas, os 34 vão para as pontas do trecho e se dividem (4 → 2 + 2, 3 → 2 + 1); com uma ponta solta, ela
    /// fica com a metade maior.
    /// </summary>
    public class BlocosDe34NasPontasTests
    {
        private readonly ITestOutputHelper saida;

        public BlocosDe34NasPontasTests(ITestOutputHelper saida) => this.saida = saida;

        /// <summary>Sem 4 e 9: os trechos fecham com mais blocos de 34.</summary>
        private static ConfiguracaoPrimeiraFiada SemCompensadores()
        {
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            var pecas = configuracao.Linhas["14x39"].Pecas;
            foreach (var comprimento in new[] { 4, 9 })
                pecas[comprimento] = pecas[comprimento] with { UsarEntreOsNos = false, UsarNasPontasSoltas = false };
            return configuracao;
        }

        private static EixoDeParede Parede(string id, double x0, double y0, double x1, double y1)
            => new(id, new Vetor2(x0, y0), new Vetor2(x1, y1), 14, ordem: long.Parse(id));

        /// <summary>Quantos 34 cada trecho tem no início, no fim e no miolo (grupos de ponta = especiais antes do 1º inteiro).</summary>
        private List<(SegmentoPosicionado trecho, int inicio, int fim, int miolo)> Contar(FiadaModulada fiada)
        {
            var contagens = new List<(SegmentoPosicionado, int, int, int)>();
            foreach (var trecho in fiada.Entrada.Segmentos)
            {
                var pecas = fiada.Pecas.Where(p => p.CentroNaLinhaCm > trecho.InicioNaLinhaCm && p.CentroNaLinhaCm < trecho.FimNaLinhaCm)
                                       .OrderBy(p => p.InicioNaLinhaCm).Select(p => p.Peca.ComprimentoCm).ToList();
                var antes = pecas.TakeWhile(c => c != 39).Count();
                var depois = Enumerable.Reverse(pecas).TakeWhile(c => c != 39).Count();
                if (antes == pecas.Count) continue;
                var inicio = pecas.Take(antes).Count(c => c == 34);
                var fim = pecas.Skip(pecas.Count - depois).Count(c => c == 34);
                var miolo = pecas.Count(c => c == 34) - inicio - fim;
                saida.WriteLine($"{trecho}: {string.Join(" ", pecas)} → 34: {inicio} + {fim} (miolo {miolo})");
                contagens.Add((trecho, inicio, fim, miolo));
            }
            return contagens;
        }

        [Fact]
        public void Par4SemJanelas_CadaMetadeDivideOs34()
        {
            var eixos = new[]
            {
                Parede("1516917", 462, 1052, 982, 1052),
                Parede("1516687", 462, 840, 462, 1114),
                Parede("1517422", 982, 840, 982, 1114),
                Parede("1517051", 722, 602, 722, 1052),
            };
            var plano = PlanejadorComPrevisao.Planejar(eixos, SemCompensadores(), eixos.Select(e => e.Id).ToHashSet());

            var linha = plano.Linhas.Single(l => l.Linha.Paredes.Contains("1516917"));
            var contagens = Contar(linha.PrimeiraFiada);

            Assert.Contains(contagens, c => c.inicio + c.fim + c.miolo >= 2);
            Assert.All(contagens, c =>
            {
                Assert.Equal(0, c.miolo);
                Assert.True(Math.Abs(c.inicio - c.fim) <= 1, $"{c.trecho}: {c.inicio} + {c.fim}");
            });
        }

        [Fact]
        public void PontaSolta_FicaComAMetadeMaior()
        {
            // Parede com L no início e ponta solta no fim; comprimentos variados para cair em 1, 2, 3 e 4 blocos de 34.
            var vistos = new HashSet<int>();
            for (var comprimento = 200; comprimento <= 400; comprimento += 5)
            {
                var eixos = new[]
                {
                    Parede("1", 0, 0, comprimento, 0),
                    Parede("2", 0, 0, 0, 300),
                };
                var plano = PlanejadorComPrevisao.Planejar(eixos, SemCompensadores(), new HashSet<string> { "1", "2" });
                var linha = plano.Linhas.Single(l => l.Linha.Paredes.Contains("1"));
                foreach (var (trecho, inicio, fim, miolo) in Contar(linha.PrimeiraFiada))
                {
                    var total = inicio + fim + miolo;
                    if (total == 0) continue;
                    var soltaNoFim = trecho.Segmento.PontaFim == TipoDePonta.Livre;
                    var soltaNoInicio = trecho.Segmento.PontaInicio == TipoDePonta.Livre;
                    if (soltaNoFim == soltaNoInicio) continue;

                    vistos.Add(total);
                    var naSolta = soltaNoFim ? fim : inicio;
                    Assert.True(miolo == 0 && naSolta == (total + 1) / 2, $"{comprimento} cm, {trecho}: {inicio} + {fim} (miolo {miolo})");
                }
            }

            saida.WriteLine($"quantidades vistas: {string.Join(", ", vistos.OrderBy(v => v))}");
            Assert.Contains(1, vistos);
            Assert.Contains(3, vistos);
        }
    }
}
