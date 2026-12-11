using JFSForge.Core.PrimeiraFiada.Aberturas;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Geometria;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using JFSForge.Core.PrimeiraFiada.Nos;
using Xunit;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>
    /// Caso especial do degrau na fachada (11/12/2026): parede com janela e nó apertado na ponta (o 54 não cabe) é modulada
    /// sem considerar portas e janelas. Geometria da PAR5 do TIPO TORREC (leituras de 11/12).
    /// </summary>
    public class NosApertadosTests
    {
        private static EixoDeParede Parede(string id, double x0, double y0, double x1, double y1, params AberturaNaParede[] aberturas)
            => new EixoDeParede(id, new Vetor2(x0, y0), new Vetor2(x1, y1), 14, ordem: long.Parse(id)).ComAberturas(aberturas);

        private static AberturaNaParede Janela(string id, double inicio, double fim) => new(id, TipoDeAbertura.Janela, inicio, fim, 100, 221);

        /// <summary>PAR7 (y=1032) → PAR5 (y=1052, janela) → PAR8 (y=1032); PAR46 e PAR48 fazem o degrau de 20 cm.</summary>
        private static EixoDeParede[] DegrauDaPar5() => new[]
        {
            Parede("1519198", 1892, 1052, 2152, 1052, Janela("1", 52, 173)),       // PAR5
            Parede("1518457", 982, 1032, 1892, 1032, Janela("2", 292, 413)),       // PAR7
            Parede("1519379", 1892, 1032, 1892, 1114),                              // PAR46
            Parede("1519682", 2152, 602, 2152, 1247),                               // PAR48
            Parede("1520005", 2152, 1032, 2354, 1032),                              // PAR8
        };

        [Fact]
        public void DegrauNaFachada_SoAParedeComJanelaENoApertadoPerdeAsAberturas()
        {
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            var ids = NosApertados.ParedesSemAberturas(DegrauDaPar5(), configuracao);

            // PAR5: as duas pontas ficam a 20 cm de outro encontro. A PAR7 só tem uma ponta apertada: fica como está.
            Assert.Contains("1519198", ids);
            Assert.DoesNotContain("1518457", ids);
            // Sem aberturas não há o que tirar.
            Assert.DoesNotContain("1519379", ids);
            Assert.DoesNotContain("1519682", ids);
        }

        [Fact]
        public void ParedeComJanelaSemNoApertado_FicaComAsAberturas()
        {
            // PAR4 (leitura de 10/12): 520 cm, duas janelas, T nas pontas e no meio, nós longe uns dos outros.
            var eixos = new[]
            {
                Parede("1516917", 462, 1052, 982, 1052, Janela("1", 52, 173), Janela("2", 347, 468)),
                Parede("1516687", 462, 840, 462, 1114),
                Parede("1517422", 982, 840, 982, 1114),
                Parede("1517051", 722, 602, 722, 1052),
            };
            Assert.Empty(NosApertados.ParedesSemAberturas(eixos, ConfiguracaoPrimeiraFiada.Fabrica()));
        }

        [Fact]
        public void AberturasDesligadas_NaoMudaNada()
        {
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            configuracao.Aberturas.ConsiderarNaModulacao = false;
            Assert.Empty(NosApertados.ParedesSemAberturas(DegrauDaPar5(), configuracao));
        }

        [Fact]
        public void SemAberturasNasApertadas_TiraSoDasParedesDoCasoEspecial()
        {
            var eixos = NosApertados.SemAberturasNasApertadas(DegrauDaPar5(), ConfiguracaoPrimeiraFiada.Fabrica(), out var ids);
            foreach (var eixo in eixos)
                Assert.Equal(ids.Contains(eixo.Id) ? 0 : DegrauDaPar5().Single(e => e.Id == eixo.Id).Aberturas.Count, eixo.Aberturas.Count);
        }
    }
}
