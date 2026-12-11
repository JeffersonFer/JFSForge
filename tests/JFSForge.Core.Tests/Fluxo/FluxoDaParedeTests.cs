using JFSForge.Core.Fluxo;
using Xunit;

namespace JFSForge.Core.Tests.Fluxo
{
    /// <summary>docs/agrupador.md G16: refazer reabre as seguintes, limpar parede zera, limpar aço volta para armar.</summary>
    public class FluxoDaParedeTests
    {
        private static readonly EtapaDaParede[] Todas = FluxoDaParede.Ordem.ToArray();

        [Fact]
        public void EtapasEmOrdem_FinalizaAParede()
        {
            var feitas = Array.Empty<EtapaDaParede>() as IEnumerable<EtapaDaParede>;
            foreach (var etapa in Todas)
                feitas = FluxoDaParede.Concluir(feitas, etapa);

            Assert.True(FluxoDaParede.Finalizada(feitas));
            Assert.Null(FluxoDaParede.DescreverPendencias(feitas));
        }

        [Fact]
        public void RefazerFiadasNumaParedeArmada_ReabreTodasAsSeguintes()
        {
            var feitas = FluxoDaParede.Concluir(Todas, EtapaDaParede.Fiadas);

            Assert.Equal(new[] { EtapaDaParede.Fiadas }, feitas);
            Assert.Equal("Falta: completar → compatibilizar → armar", FluxoDaParede.DescreverPendencias(feitas));
        }

        [Fact]
        public void RefazerCompletar_ReabreCompatibilizarEArmar()
        {
            var feitas = FluxoDaParede.Concluir(Todas, EtapaDaParede.Completar);

            Assert.Equal(new[] { EtapaDaParede.Fiadas, EtapaDaParede.Completar }, feitas);
        }

        [Fact]
        public void EtapaForaDeOrdem_ContaMasAsAnterioresContinuamPendentes()
        {
            var feitas = FluxoDaParede.Concluir(new[] { EtapaDaParede.Fiadas }, EtapaDaParede.Armar);

            Assert.Equal(new[] { EtapaDaParede.Completar, EtapaDaParede.Compatibilizar }, FluxoDaParede.Pendentes(feitas));
        }

        [Fact]
        public void LimparParedeZera_LimparAcoVoltaParaArmar()
        {
            var dados = new DadosDoFluxo();
            dados.Concluir(new[] { "A", "B" }, EtapaDaParede.Fiadas);
            dados.Concluir(new[] { "A", "B" }, EtapaDaParede.Completar);
            dados.Concluir(new[] { "A", "B" }, EtapaDaParede.Compatibilizar);
            dados.Concluir(new[] { "A", "B" }, EtapaDaParede.Armar);

            dados.Zerar(new[] { "A" });
            dados.TirarAco(new[] { "B" });

            Assert.Empty(dados.Etapas("A"));
            Assert.Equal(new[] { EtapaDaParede.Armar }, FluxoDaParede.Pendentes(dados.Etapas("B")));
            Assert.Empty(dados.Etapas("NUNCA-VISTA"));
        }
    }
}
