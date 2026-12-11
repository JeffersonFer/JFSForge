using JFSForge.Core.Niveis;
using Xunit;

namespace JFSForge.Core.Tests.Niveis
{
    public class AgrupadorDeNiveisTests
    {
        [Fact]
        public void ToposProximos_ViramOMesmoNivel_DoMaisAltoParaOMaisBaixo()
        {
            var niveis = AgrupadorDeNiveis.Agrupar(new[]
            {
                new TopoDeElemento(1, CategoriaDoNivel.Piso, 2996, 100),
                new TopoDeElemento(2, CategoriaDoNivel.Viga, 3004, 10),
                new TopoDeElemento(3, CategoriaDoNivel.Viga, -150, 10),
                new TopoDeElemento(4, CategoriaDoNivel.Piso, 6000, 50),
            }, 10);

            Assert.Equal(new[] { 6000, 3000, -150 }, niveis.Select(nivel => nivel.CotaMm));
            Assert.Equal(1, niveis[1].Quantos(CategoriaDoNivel.Piso));
            Assert.Equal(1, niveis[1].Quantos(CategoriaDoNivel.Viga));
        }

        [Fact]
        public void Representante_EhOMaiorDaCategoria()
        {
            var nivel = AgrupadorDeNiveis.Agrupar(new[]
            {
                new TopoDeElemento(1, CategoriaDoNivel.Viga, 3000, 10),
                new TopoDeElemento(2, CategoriaDoNivel.Viga, 3000, 40),
                new TopoDeElemento(3, CategoriaDoNivel.Piso, 3000, 5),
            }, 10).Single();

            Assert.Equal(2, nivel.Representante(CategoriaDoNivel.Viga)!.Id);
            Assert.Equal(3, nivel.Representante(CategoriaDoNivel.Piso)!.Id);
        }

        [Theory]
        [InlineData(3000, "+3,000")]
        [InlineData(-150, "-0,150")]
        [InlineData(0, "±0,000")]
        [InlineData(2955, "+2,955")]
        [InlineData(12345, "+12,345")]
        public void Formatar_SempreComTresCasas(int cotaMm, string esperado) =>
            Assert.Equal(esperado, AgrupadorDeNiveis.Formatar(cotaMm));

        [Fact]
        public void Nome_ComPrefixoDaFerramenta()
        {
            var nivel = AgrupadorDeNiveis.Agrupar(new[] { new TopoDeElemento(1, CategoriaDoNivel.Piso, -150, 1) }, 10).Single();

            Assert.Equal("-0,150", nivel.Rotulo);
            Assert.Equal("JFS Nível -0,150", nivel.Nome);
        }

        [Fact]
        public void Normalizar_CompletaOQueFaltaETiraCoresInvalidas()
        {
            var config = new ConfiguracaoDeNiveis
            {
                PrecisaoMm = 7,
                ComentarioDasVigas = "   ",
                VistasDosFiltros = null!,
                Legenda = null!,
                Cores = new Dictionary<string, string> { ["0"] = "#00ff00", ["3000"] = "verde" },
                CoresPreferenciais = new List<string> { "#aa0000", "xx" },
                NaoColorir = new List<int> { 3000, 3000 },
            }.Normalizar();

            Assert.Equal(AgrupadorDeNiveis.PrecisaoPadrao, config.PrecisaoMm);
            Assert.Equal(ConfiguracaoDeNiveis.PadraoDoComentarioDasVigas, config.ComentarioDasVigasEmUso);
            Assert.True(config.VistasDosFiltros.Alguma);
            Assert.Equal(ConfiguracaoDaLegenda.NomePadrao, config.Legenda.NomeEmUso);
            Assert.Equal(new Dictionary<string, string> { ["0"] = "#00FF00" }, config.Cores);
            Assert.Equal(new[] { "#AA0000" }, config.CoresPreferenciais);
            Assert.Equal(new[] { 3000 }, config.NaoColorir);
        }

        [Fact]
        public void NomeDaLegenda_SemEspacosEVazioVoltaAoPadrao()
        {
            Assert.Equal("MINHA LEGENDA", new ConfiguracaoDaLegenda { Nome = "  MINHA LEGENDA " }.NomeEmUso);
            Assert.Equal(ConfiguracaoDaLegenda.NomePadrao, new ConfiguracaoDaLegenda { Nome = " " }.NomeEmUso);
        }

        [Fact]
        public void NaoColorir_FicaForaENaoGastaPreferencial()
        {
            var niveis = AgrupadorDeNiveis.Agrupar(new[]
            {
                new TopoDeElemento(1, CategoriaDoNivel.Piso, 6000, 1),
                new TopoDeElemento(2, CategoriaDoNivel.Piso, 3000, 1),
                new TopoDeElemento(3, CategoriaDoNivel.Piso, 0, 1),
            }, 10);

            var cores = PaletaDeNiveis.Resolver(niveis, new Dictionary<string, string>(), new[] { "#111111", "#222222" }, new[] { 3000 });

            Assert.False(cores.ContainsKey(3000));
            Assert.Equal("#111111", cores[6000]);
            Assert.Equal("#222222", cores[0]);
        }

        [Fact]
        public void PrecisaoInvalida_UsaCentimetro() =>
            Assert.Equal(3000, AgrupadorDeNiveis.Arredondar(2996, 7));

        [Fact]
        public void FiltrosDeNivel_VaoParaOTopo_EOsOutrosMantemAOrdem()
        {
            var ordem = OrdemDosFiltros.ComOsDeNivelNoTopo(new[] { 10, 20, 2, 30 }, new[] { 1, 2 });

            Assert.Equal(new[] { 1, 2, 10, 20, 30 }, ordem);
            Assert.False(OrdemDosFiltros.JaEstaoNoTopo(new[] { 10, 1, 2 }, new[] { 1, 2 }));
            Assert.True(OrdemDosFiltros.JaEstaoNoTopo(new[] { 1, 2, 10 }, new[] { 1, 2 }));
        }

        [Fact]
        public void Cores_UsaAEscolhidaEPreencheComAPaleta()
        {
            var niveis = AgrupadorDeNiveis.Agrupar(new[]
            {
                new TopoDeElemento(1, CategoriaDoNivel.Piso, 3000, 1),
                new TopoDeElemento(2, CategoriaDoNivel.Piso, 0, 1),
            }, 10);

            var cores = PaletaDeNiveis.Resolver(niveis, new Dictionary<string, string> { ["0"] = "#00ff00", ["3000"] = "verde" });

            Assert.Equal("#00FF00", cores[0]);
            Assert.Equal(PaletaDeNiveis.Preferenciais[0], cores[3000]);
        }

        [Fact]
        public void Preferenciais_NaOrdem_DepoisAleatoriasEstaveis()
        {
            var niveis = AgrupadorDeNiveis.Agrupar(new[] { 9000, 6000, 3000, 0 }
                .Select((cota, i) => new TopoDeElemento(i, CategoriaDoNivel.Piso, cota, 1)), 10);
            var escolhidas = new Dictionary<string, string> { ["6000"] = "#123456" };

            var cores = PaletaDeNiveis.Resolver(niveis, escolhidas, new[] { "#aa0000", "#00bb00" });

            Assert.Equal("#AA0000", cores[9000]);
            Assert.Equal("#123456", cores[6000]); // escolhida não gasta preferencial
            Assert.Equal("#00BB00", cores[3000]);
            Assert.True(PaletaDeNiveis.EhCor(cores[0]));
            Assert.Equal(cores[0], PaletaDeNiveis.Resolver(niveis, escolhidas, new[] { "#aa0000", "#00bb00" })[0]);
            Assert.NotEqual(PaletaDeNiveis.Aleatoria(3000), PaletaDeNiveis.Aleatoria(3010));
        }
    }
}
