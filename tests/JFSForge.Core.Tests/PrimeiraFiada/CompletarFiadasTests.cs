using JFSForge.Core.PrimeiraFiada.Completar;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using Xunit;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>D19: quantas fiadas cabem, a sobra e a fiada especial.</summary>
    public class CompletarFiadasTests
    {
        private static CalculoDasFiadas Calcular(double altura) => CalculoDasFiadas.Calcular(altura, ConfiguracaoPrimeiraFiada.Fabrica(), juntaCm: 1);

        [Fact]
        public void AlturaMultiplaDaFiada_SoFiadasInteiras()
        {
            var calculo = Calcular(280);

            Assert.Equal(14, calculo.FiadasInteiras);
            Assert.Null(calculo.Especial);
            Assert.Null(calculo.Problema);
            Assert.Empty(calculo.PosicoesDaEspecial);
            Assert.Equal(14, calculo.Fiadas(null).Count);
        }

        [Fact]
        public void SobraDe12_BlocoDe11_EntraEmQualquerFiadaAcimaDaSegunda()
        {
            var calculo = Calcular(292);

            Assert.Equal(14, calculo.FiadasInteiras);
            Assert.Equal(new FiadaEspecial(11, EhBlocoDe11: true), calculo.Especial);
            Assert.Equal(Enumerable.Range(3, 13), calculo.PosicoesDaEspecial);
            Assert.Equal(15, calculo.PosicaoSugerida);

            // Especial na 10ª: ela começa em 180 e a 11ª sobe só 12 cm (bloco de 11 + junta).
            var fiadas = calculo.Fiadas(10);
            Assert.Equal(15, fiadas.Count);
            Assert.Equal(180, fiadas[9].BaseCm, 6);
            Assert.NotNull(fiadas[9].Especial);
            Assert.Equal(192, fiadas[10].BaseCm, 6);
            Assert.Equal(272, fiadas[14].BaseCm, 6);
            Assert.Equal(280, calculo.Fiadas(15)[14].BaseCm, 6); // especial no topo: começa em 280 e fecha em 292
            Assert.Equal(new[] { 1, 2, 1, 2 }, fiadas.Take(4).Select(fiada => fiada.PadraoCopiado));
        }

        [Fact]
        public void OutraSobra_BlocoComAAlturaDaSobraMenosAJunta()
        {
            var calculo = Calcular(289);

            Assert.Equal(new FiadaEspecial(8, EhBlocoDe11: false), calculo.Especial);
            Assert.Null(calculo.Problema);
        }

        [Fact]
        public void SemBlocoDe11NaConfig_SobraDe12ViraBlocoCortado()
        {
            var config = ConfiguracaoPrimeiraFiada.Fabrica();
            config.CompletarFiadas.ConsiderarBlocoDe11 = false;

            var calculo = CalculoDasFiadas.Calcular(292, config, juntaCm: 1);

            Assert.Equal(new FiadaEspecial(11, EhBlocoDe11: false), calculo.Especial); // sem bloco de 11: cortado
        }

        [Fact]
        public void SobraPequenaDemais_FicaSemBlocoComProblema()
        {
            var calculo = Calcular(283);

            Assert.Null(calculo.Especial);
            Assert.NotNull(calculo.Problema);
            Assert.Equal(14, calculo.Fiadas(5).Count); // posição ignorada: não há especial
        }

        [Fact]
        public void ParedesDeMesmaAltura_FicamNoMesmoCard()
        {
            var alturas = new Dictionary<string, double> { ["a"] = 280, ["b"] = 280.05, ["c"] = 292 };

            var grupos = AgrupamentoPorAltura.Agrupar(alturas, ConfiguracaoPrimeiraFiada.Fabrica(), juntaCm: 1);

            Assert.Equal(2, grupos.Count);
            Assert.Equal(new[] { "a", "b" }, grupos[0].Paredes);
            Assert.Equal(new[] { "c" }, grupos[1].Paredes);
        }
    }
}
