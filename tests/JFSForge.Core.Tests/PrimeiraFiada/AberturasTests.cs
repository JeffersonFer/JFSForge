using JFSForge.Core.PrimeiraFiada.Aberturas;
using JFSForge.Core.PrimeiraFiada.Geometria;
using JFSForge.Core.PrimeiraFiada.Nos;
using Xunit;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    public class AberturasTests
    {
        private static readonly AberturaNaParede Porta = new("10", TipoDeAbertura.Porta, 82.3, 162.3, 0, 210);
        private static readonly AberturaNaParede Janela = new("11", TipoDeAbertura.Janela, 200, 320, 100, 220);

        [Fact]
        public void Porta_CortaAsDuasPrimeirasFiadas_JanelaNenhuma()
        {
            Assert.True(Porta.CortaAFaixa(0, 20));
            Assert.True(Porta.CortaAFaixa(20, 40));
            Assert.False(Janela.CortaAFaixa(0, 20));
            Assert.False(Janela.CortaAFaixa(20, 40));
            Assert.True(Janela.CortaAFaixa(100, 120));
            Assert.Equal(80, Porta.LarguraCm, 6);
        }

        [Fact]
        public void Eixo_GuardaAsAberturasEmOrdem_SemMudarOResto()
        {
            var eixo = new EixoDeParede("1", new Vetor2(0, 0), new Vetor2(400, 0), 14, ordem: 7);

            var comAberturas = eixo.ComAberturas(new[] { Janela, Porta });

            Assert.Empty(eixo.Aberturas);
            Assert.Equal(new[] { "10", "11" }, comAberturas.Aberturas.Select(abertura => abertura.Id));
            Assert.Equal((eixo.Id, eixo.Inicio, eixo.Fim, eixo.EspessuraCm, eixo.Ordem),
                         (comAberturas.Id, comAberturas.Inicio, comAberturas.Fim, comAberturas.EspessuraCm, comAberturas.Ordem));
        }

        [Fact]
        public void Invertida_MedeDoOutroExtremo()
        {
            var invertida = Porta.Invertida(400);

            Assert.Equal(237.7, invertida.InicioCm, 6);
            Assert.Equal(317.7, invertida.FimCm, 6);
            Assert.Equal(Porta.TopoCm, invertida.TopoCm);
        }

        [Fact]
        public void PlantaAleatoria_AberturasDentroDasParedes_PortasCortamAsDuasFiadas()
        {
            var paredes = PlantasComAberturas.Aleatoria();
            var aberturas = paredes.SelectMany(parede => parede.Aberturas.Select(abertura => (parede, abertura))).ToList();

            Assert.Equal(5, aberturas.Count);
            Assert.All(aberturas, item => Assert.InRange(item.abertura.FimCm, item.abertura.InicioCm, item.parede.ComprimentoCm));
            Assert.All(aberturas.Where(item => item.abertura.Tipo == TipoDeAbertura.Porta),
                       item => Assert.True(item.abertura.CortaAFaixa(0, 20) && item.abertura.CortaAFaixa(20, 40)));
            Assert.All(aberturas.Where(item => item.abertura.Tipo == TipoDeAbertura.Janela),
                       item => Assert.False(item.abertura.CortaAFaixa(0, 40)));
        }

        [Fact]
        public void PlantaModular_SeteAberturas_JanelaAteOChaoCortaComoPorta()
        {
            var paredes = PlantasComAberturas.Modular();
            var aberturas = paredes.SelectMany(parede => parede.Aberturas.Select(abertura => (parede, abertura))).ToList();

            Assert.Equal(7, aberturas.Count);
            Assert.Equal(12, PlantasComAberturas.ProcessadasDaModular().Count);
            Assert.All(aberturas, item => Assert.InRange(item.abertura.FimCm, item.abertura.InicioCm, item.parede.ComprimentoCm));

            var janelaAteOChao = aberturas.Single(item => item.abertura.Id == "1152186").abertura;
            Assert.True(janelaAteOChao.CortaAFaixa(0, 20) && janelaAteOChao.CortaAFaixa(20, 40));

            var paredeLonga = paredes.Single(parede => parede.Id == "1139748");
            Assert.Equal(new[] { "1152186", "1150334", "1151429" }, paredeLonga.Aberturas.Select(abertura => abertura.Id));
        }

        [Fact]
        public void AberturaSemLarguraOuAltura_NaoECriada()
        {
            Assert.Throws<ArgumentException>(() => new AberturaNaParede("x", TipoDeAbertura.Porta, 50, 50, 0, 210));
            Assert.Throws<ArgumentException>(() => new AberturaNaParede("x", TipoDeAbertura.Janela, 50, 90, 100, 100));
        }
    }
}
