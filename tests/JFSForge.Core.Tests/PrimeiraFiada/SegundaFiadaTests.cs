using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Existentes;
using JFSForge.Core.PrimeiraFiada.Geometria;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using JFSForge.Core.PrimeiraFiada.Nos;
using Xunit.Abstractions;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>Gerar 2ª fiada sobre a 1ª que já existe no modelo (consolidação, D13).</summary>
    public class SegundaFiadaTests
    {
        private readonly ITestOutputHelper saida;

        public SegundaFiadaTests(ITestOutputHelper saida)
        {
            this.saida = saida;
        }

        private static EixoDeParede Parede(string id, double inicioX, double inicioY, double fimX, double fimY)
            => new(id, new Vetor2(inicioX, inicioY), new Vetor2(fimX, fimY), 14, long.Parse(id));

        private static EixoDeParede[] PlantaModular() => new[]
        {
            Parede("1136436", 0, 245, 450, 245), Parede("1136437", 450, 245, 450, 0),
            Parede("1136438", 450, 0, 0, 0), Parede("1136439", 0, 0, 0, 245),
            Parede("1136440", 225, 245, 225, 155), Parede("1136441", 225, 155, 450, 155),
            Parede("1136442", 115, 0, 115, 345), Parede("1136443", 115, 345, 282, 345),
        };

        private static EixoDeParede[] PlantaAleatoria() => new[]
        {
            Parede("1135726", 0, 266, 440, 266), Parede("1135785", 440, 266, 440, 0),
            Parede("1135881", 440, 0, 0, 0), Parede("1135921", 0, 0, 0, 266),
            Parede("1136042", 256, 266, 256, 176), Parede("1136109", 256, 176, 440, 176),
            Parede("1136231", 113, 0, 113, 340), Parede("1136301", 113, 340, 283, 340),
        };

        /// <summary>Lança a 1ª fiada da planta inteira e devolve os blocos, como se estivessem no modelo.</summary>
        private static (PlanoDaPrimeiraFiada plano, List<BlocoExistente> blocos) PrimeiraFiadaLancada(EixoDeParede[] paredes)
        {
            var plano = PlanejadorComPrevisao.Planejar(paredes, ConfiguracaoPrimeiraFiada.Fabrica());
            var blocos = plano.Linhas
                .SelectMany(linha => linha.PrimeiraFiada.Pecas.Select(peca => BlocoExistente.DaPeca(linha.PrimeiraFiada, peca)))
                .ToList();
            return (plano, blocos);
        }

        [Theory]
        [InlineData("modular")]
        [InlineData("aleatoria")]
        public void SegundaSobreAPrimeiraExistente_FechaSemJuntaAPrumo(string planta)
        {
            var paredes = planta == "modular" ? PlantaModular() : PlantaAleatoria();
            var (planoDaPrimeira, blocos) = PrimeiraFiadaLancada(paredes);

            var plano = PlanejadorDaSegundaFiada.Planejar(paredes, ConfiguracaoPrimeiraFiada.Fabrica(),
                paredes.Select(parede => parede.Id).ToHashSet(), blocos);

            foreach (var linha in plano.Linhas)
            {
                var prevista = planoDaPrimeira.Linhas.Single(prevista => prevista.Linha.Id == linha.Linha.Id).SegundaFiadaPrevista;
                saida.WriteLine($"{string.Join(",", linha.Linha.Paredes)}: [{string.Join(" ", linha.SegundaFiada.Pecas.Select(peca => peca.Peca.ComprimentoCm))}]" +
                                $" | prevista [{string.Join(" ", prevista.Pecas.Select(peca => peca.Peca.ComprimentoCm))}] | {string.Join("; ", linha.MotivosDeAmarracao)}");
            }

            Assert.All(plano.Linhas, linha => Assert.True(linha.SegundaFiada.Completa, string.Join(", ", linha.Linha.Paredes)));
            Assert.All(plano.Linhas, linha => Assert.DoesNotContain(linha.MotivosDeAmarracao, motivo => motivo.Contains("a prumo")));
            Assert.All(plano.Linhas, linha => Assert.NotEmpty(linha.JuntasDaPrimeira));
        }

        [Fact]
        public void SegundaInverteQuemPassaDaPrimeiraExistente()
        {
            var paredes = PlantaModular();
            var (planoDaPrimeira, blocos) = PrimeiraFiadaLancada(paredes);

            var plano = PlanejadorDaSegundaFiada.Planejar(paredes, ConfiguracaoPrimeiraFiada.Fabrica(),
                paredes.Select(parede => parede.Id).ToHashSet(), blocos);

            foreach (var no in plano.Grafo.Nos.Where(no => no.Bracos.Count > 1))
            {
                var noDaPrimeira = planoDaPrimeira.Grafo.Nos.Single(outro => outro.Posicao.DistanciaAte(no.Posicao) < 1);
                var passaNaPrimeira = planoDaPrimeira.QuemPassa[noDaPrimeira.Id];
                Assert.False(plano.QuemPassa[no.Id].Overlaps(passaNaPrimeira), $"{no.Tipo} {no.Posicao}");
                Assert.NotEmpty(plano.QuemPassa[no.Id]);
            }
        }

        [Fact]
        public void SegundaParedePorParede_MesmoResultadoQueTodasJuntas()
        {
            // Gerar a 2ª uma parede de cada vez dá o mesmo que gerar todas juntas: a 2ª é sempre o inverso da 1ª existente.
            var paredes = PlantaModular();
            var (_, blocos) = PrimeiraFiadaLancada(paredes);
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();

            var todasJuntas = PlanejadorDaSegundaFiada.Planejar(paredes, configuracao, paredes.Select(parede => parede.Id).ToHashSet(), blocos);

            foreach (var parede in paredes)
            {
                var sozinha = PlanejadorDaSegundaFiada.Planejar(paredes, configuracao, new HashSet<string> { parede.Id }, blocos);

                string Pecas(PlanoDaSegundaFiada plano) => string.Join(" ", plano.Linhas
                    .SelectMany(linha => linha.SegundaFiada.Pecas.Where(peca => peca.ParedeId == parede.Id))
                    .OrderBy(peca => peca.InicioNaLinhaCm)
                    .Select(peca => $"{peca.Peca.ComprimentoCm}@{peca.InicioNaLinhaCm:0.#}"));

                Assert.Equal(Pecas(todasJuntas), Pecas(sozinha));
            }
        }
    }
}
