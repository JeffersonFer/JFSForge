using JFSForge.Core.PrimeiraFiada.Completar;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using Xunit;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>Autocompletar (docs/autocompletar.md): só completa onde as fiadas batem, com a pilha semeada.</summary>
    public class AutocompletarTests
    {
        private static ConfiguracaoPrimeiraFiada Config() => ConfiguracaoPrimeiraFiada.Fabrica();

        private static DecisaoDoAutocompletar Avaliar(double altura, ConfiguracaoPrimeiraFiada? config = null, params Interferencia[] interferencias)
        {
            config ??= Config();
            return DecisaoDoAutocompletar.Avaliar(CalculoDasFiadas.Calcular(altura, config, juntaCm: 1), interferencias, config, juntaCm: 1);
        }

        [Fact]
        public void AlturaMultipla_CompletaComAPilhaSemeada()
        {
            var decisao = Avaliar(280);

            Assert.True(decisao.Completa);
            Assert.Null(decisao.Motivo);
            Assert.Equal(14, decisao.Pilha.Count);
            Assert.All(decisao.Pilha, fiada => Assert.Equal(TipoDeFiada.Normal, fiada.Tipo));
        }

        [Fact]
        public void SobraDe11_UsaOBlocoDe11_OuCortadoSeOProjetoNaoUsa()
        {
            Assert.Equal(TipoDeFiada.Bloco11, Avaliar(292).Pilha[^1].Tipo);

            var semBloco11 = Config();
            semBloco11.CompletarFiadas.ConsiderarBlocoDe11 = false;
            var decisao = Avaliar(292, semBloco11);
            Assert.True(decisao.Completa);
            Assert.Equal(TipoDeFiada.Custom, decisao.Pilha[^1].Tipo);
            Assert.Equal(11, decisao.Pilha[^1].AlturaBlocoCm);
        }

        [Fact]
        public void LajeEntrando_PulaComOMotivo()
        {
            var laje = new Interferencia("1:2", TipoDeInterferencia.Laje, 12, 268, 280, false, 0, 0, ModoDeInterferencia.Cortar);

            var decisao = Avaliar(280, null, laje);

            Assert.False(decisao.Completa);
            Assert.Empty(decisao.Pilha);
            Assert.Contains("Laje entrando a 268 cm", decisao.Motivo);
        }

        [Fact]
        public void SobraQueNaoDaBloco_Pula()
        {
            var decisao = Avaliar(282); // sobra de 2 cm: menor que o menor bloco de ajuste

            Assert.False(decisao.Completa);
            Assert.NotNull(decisao.Motivo);
        }

        [Fact]
        public void SoCabemAsDuasPrimeiras_NadaACompletar()
        {
            var decisao = Avaliar(40);

            Assert.False(decisao.Completa);
            Assert.Contains("nada a completar", decisao.Motivo);
        }
    }
}
