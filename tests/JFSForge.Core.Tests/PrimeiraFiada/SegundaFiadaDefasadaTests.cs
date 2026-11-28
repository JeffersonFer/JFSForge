using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Existentes;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using Xunit;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>D18: a 2ª fiada é a 1ª defasada meio bloco, com os nós e os batentes corrigidos.</summary>
    public class SegundaFiadaDefasadaTests
    {
        private const double Defasagem = 20;

        /// <summary>Quantas peças da 2ª são uma peça da 1ª (mesmo comprimento) deslocada 20 cm para um dos lados.</summary>
        private static double FracaoDeslocada(FiadaModulada primeira, FiadaModulada segunda)
        {
            if (segunda.Pecas.Count == 0)
                return 1;

            var deslocadas = segunda.Pecas.Count(pecaDeCima => primeira.Pecas.Any(pecaDeBaixo =>
                pecaDeBaixo.Peca.ComprimentoCm == pecaDeCima.Peca.ComprimentoCm
                && Math.Abs(Math.Abs(pecaDeCima.InicioNaLinhaCm - pecaDeBaixo.InicioNaLinhaCm) - Defasagem) < 0.2));

            return (double)deslocadas / segunda.Pecas.Count;
        }

        [Fact]
        public void PlantaModular_SegundaEhAPrimeiraDeslocada_SemJuntaAPrumo()
        {
            var plano = PlanejadorComPrevisao.Planejar(PlantasComAberturas.Modular(), ConfiguracaoPrimeiraFiada.Fabrica(),
                                                       PlantasComAberturas.ProcessadasDaModular());

            var pecasDaSegunda = plano.Linhas.Sum(linha => linha.SegundaFiadaPrevista.Pecas.Count);
            var deslocadas = plano.Linhas.Sum(linha => FracaoDeslocada(linha.PrimeiraFiada, linha.SegundaFiadaPrevista) * linha.SegundaFiadaPrevista.Pecas.Count);

            // As pontas junto dos nós e os batentes são refeitos; o resto é a 1ª deslocada.
            Assert.True(deslocadas / pecasDaSegunda > 0.6, $"só {deslocadas / pecasDaSegunda:P0} das peças da 2ª são a 1ª deslocada");
            Assert.All(plano.Linhas, linha =>
            {
                Assert.True(linha.SegundaFiadaPrevista.Completa);
                Assert.DoesNotContain(linha.MotivosDeAmarracao, motivo => motivo.Contains("prumo"));
                Assert.Equal(linha.SegundaFiadaPrevista.Entrada.Segmentos.Count, linha.LadosDaSegunda.Count);
            });
        }

        [Fact]
        public void ParedeInteira_UmLadoSoPorLinha()
        {
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            configuracao.SegundaFiada.Direcao = DirecaoDaDefasagem.ParedeInteira;

            var plano = PlanejadorComPrevisao.Planejar(PlantasComAberturas.Modular(), configuracao, PlantasComAberturas.ProcessadasDaModular());

            Assert.All(plano.Linhas, linha => Assert.True(linha.LadosDaSegunda.Distinct().Count() <= 1, $"linha {linha.Linha.Id}: {string.Join("", linha.LadosDaSegunda)}"));
        }

        [Fact]
        public void BotaoSegundaFiada_DaOMesmoQueAPrevisao()
        {
            // A 1ª da previsão "lançada" no modelo; o botão 2ª Fiada (que lê os blocos) usa a mesma função e chega à mesma 2ª.
            var eixos = PlantasComAberturas.Modular();
            var processadas = PlantasComAberturas.ProcessadasDaModular();
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            var previsao = PlanejadorComPrevisao.Planejar(eixos, configuracao, processadas);
            var blocos = previsao.Linhas
                .SelectMany(linha => linha.PrimeiraFiada.Pecas.Select(peca => BlocoExistente.DaPeca(linha.PrimeiraFiada, peca)))
                .ToList();

            var segunda = PlanejadorDaSegundaFiada.Planejar(eixos, configuracao, processadas, blocos);

            foreach (var linha in segunda.Linhas)
            {
                var prevista = previsao.Linhas.Single(planejada => planejada.Linha.Paredes.SequenceEqual(linha.Linha.Paredes));
                Assert.Equal(prevista.SegundaFiadaPrevista.Pecas.Select(peca => peca.Peca.ComprimentoCm),
                             linha.SegundaFiada.Pecas.Select(peca => peca.Peca.ComprimentoCm));
            }
        }
    }
}
