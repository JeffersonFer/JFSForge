using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Geometria;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using JFSForge.Core.PrimeiraFiada.Nos;
using Xunit;
using Xunit.Abstractions;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>
    /// Caso raro (PAR17, 10/12/2026): L no início e T a 50 cm. Com o 54 centrado no T sobram 29 cm até o canto, onde nada
    /// cabe. O 54 sai do centro o mínimo para caber uma peça (até o limite da linha, 20 cm de fábrica).
    /// </summary>
    public class PecaDeTDeslocadaTests
    {
        private readonly ITestOutputHelper saida;

        public PecaDeTDeslocadaTests(ITestOutputHelper saida) => this.saida = saida;

        private static EixoDeParede[] InicioDaPar17() => new[]
        {
            new EixoDeParede("1", new Vetor2(7, 437), new Vetor2(707, 437), 14, ordem: 1),
            new EixoDeParede("2", new Vetor2(7, 437), new Vetor2(7, 137), 14, ordem: 2),
            new EixoDeParede("3", new Vetor2(57, 437), new Vetor2(57, 137), 14, ordem: 3),
        };

        private FiadaModulada PrimeiraDaPar17(ConfiguracaoPrimeiraFiada configuracao)
        {
            var plano = PlanejadorComPrevisao.Planejar(InicioDaPar17(), configuracao, new HashSet<string> { "1", "2", "3" });
            var linha = plano.Linhas.Single(l => l.Linha.Paredes.Contains("1"));
            saida.WriteLine($"1ª: {string.Join(" ", linha.PrimeiraFiada.Pecas.Take(4))}");
            saida.WriteLine($"2ª: {string.Join(" ", linha.SegundaFiadaPrevista.Pecas.Take(4))}");
            saida.WriteLine($"avisos: {string.Join(" / ", linha.PrimeiraFiada.Avisos)}");
            return linha.PrimeiraFiada;
        }

        [Fact]
        public void Par17_O54SaiDoCentro_ECabeUmaPecaNoCanto()
        {
            var primeira = PrimeiraDaPar17(ConfiguracaoPrimeiraFiada.Fabrica());

            var pecaDeT = primeira.Pecas.Single(p => p.Peca.ComprimentoCm == 54);
            var noCanto = primeira.Pecas.OrderBy(p => p.InicioNaLinhaCm).First();

            // T em 50 (parede de 43 a 57): o 54 continua cobrindo a parede inteira, deslocado o mínimo com junta normal:
            // 5 cm → 34 de −7 a 27, junta de 1 cm, 54 de 28 a 82.
            Assert.InRange(pecaDeT.InicioNaLinhaCm, 23.5, 43);
            Assert.True(pecaDeT.FimNaLinhaCm >= 57);
            Assert.Equal(5, pecaDeT.CentroNaLinhaCm - 50, 1);
            Assert.Equal(34, noCanto.Peca.ComprimentoCm);
            Assert.True(noCanto.InicioNaLinhaCm < 0, $"canto vazio: a 1ª peça começa em {noCanto.InicioNaLinhaCm:0.#}");
            Assert.DoesNotContain(primeira.Avisos, aviso => aviso.Contains("sem modulação"));
        }

        [Fact]
        public void LimiteZero_O54FicaCentrado()
        {
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            configuracao.Linhas["14x39"].Limites = configuracao.Linhas["14x39"].Limites with { DeslocamentoMaximoDaPecaDeTCm = 0 };

            var primeira = PrimeiraDaPar17(configuracao);

            Assert.Equal(50, primeira.Pecas.Single(p => p.Peca.ComprimentoCm == 54).CentroNaLinhaCm, 1);
            Assert.Contains(primeira.Avisos, aviso => aviso.Contains("sem modulação"));
        }

        [Fact]
        public void TComTrechosQueFecham_O54FicaCentrado()
        {
            // T no meio de uma parede longa: os dois lados fecham, nada muda.
            var eixos = new[]
            {
                new EixoDeParede("1", new Vetor2(0, 0), new Vetor2(600, 0), 14, ordem: 1),
                new EixoDeParede("2", new Vetor2(300, 0), new Vetor2(300, 300), 14, ordem: 2),
            };
            var plano = PlanejadorComPrevisao.Planejar(eixos, ConfiguracaoPrimeiraFiada.Fabrica(), new HashSet<string> { "1", "2" });
            var linha = plano.Linhas.Single(l => l.Linha.Paredes.Contains("1"));

            Assert.Equal(300, linha.PrimeiraFiada.Pecas.Single(p => p.Peca.ComprimentoCm == 54).CentroNaLinhaCm, 1);
        }
    }
}
