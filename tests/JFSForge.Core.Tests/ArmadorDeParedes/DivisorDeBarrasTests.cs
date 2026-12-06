using JFSForge.Core.ArmadorDeParedes;

namespace JFSForge.Core.Tests.ArmadorDeParedes
{
    /// <summary>Barras acima do máximo com transpasse. Números dos exemplos modelados à mão (parede de 1500 e de 3500).</summary>
    public class DivisorDeBarrasTests
    {
        private static readonly PontaLivre Dobra10 = new(AcrescimoCm: 0, CobrimentoCm: 3, DobraCm: 10);
        private const double Precisao = 1e-6;

        private static IReadOnlyList<BarraDoTrecho> Dividir(double comprimento, double minimo = 100) =>
            DivisorDeBarras.Dividir(comprimento, Dobra10, Dobra10, transpasseCm: 30, maximoCm: 1200, minimoCm: minimo);

        [Fact]
        public void Trecho_que_cabe_fica_numa_barra_so()
        {
            var barras = Dividir(800);

            var barra = Assert.Single(barras);
            Assert.False(barra.TranspasseA);
            Assert.False(barra.TranspasseB);
            Assert.Equal(814, barra.ComprimentoTotalCm, Precisao);
        }

        [Fact]
        public void Parede_de_1500_vira_duas_barras_como_no_exemplo()
        {
            var barras = Dividir(1500);

            Assert.Equal(2, barras.Count);
            Assert.Equal(1163, barras[0].FimCm, Precisao);      // exemplo: 1163,26
            Assert.Equal(1200, barras[0].ComprimentoTotalCm, Precisao);
            Assert.True(barras[0].TranspasseB);
            Assert.True(barras[1].TranspasseA);
            Assert.Equal(374, barras[1].ComprimentoTotalCm, Precisao); // exemplo: 373,74
        }

        [Fact]
        public void Barras_do_meio_tem_transpasse_nas_duas_pontas_e_o_maximo()
        {
            var barras = Dividir(3500, minimo: 0);

            Assert.Equal(4, barras.Count);
            Assert.All(barras.Skip(1).Take(2), barra =>
            {
                Assert.True(barra.TranspasseA && barra.TranspasseB);
                Assert.Equal(1140, barra.FimCm - barra.InicioCm, Precisao);
                Assert.Equal(1200, barra.ComprimentoTotalCm, Precisao);
            });
            Assert.Equal(3500, barras[^1].FimCm, Precisao);
        }

        [Fact]
        public void Ultima_curta_demais_tira_o_que_falta_da_anterior()
        {
            // 3500: sem mínimo a última teria 57 cm de trecho (94 cm no total).
            var barras = Dividir(3500, minimo: 150);

            Assert.Equal(150, barras[^1].ComprimentoTotalCm, Precisao);
            Assert.Equal(1200 - 56, barras[^2].ComprimentoTotalCm, Precisao);
            Assert.Equal(3500, barras[^1].FimCm, Precisao);
        }

        [Fact]
        public void Nenhuma_barra_passa_do_maximo()
        {
            foreach (var comprimento in new[] { 1187.0, 1188, 2000, 2363, 2364, 5000, 12345 })
                Assert.All(Dividir(comprimento), barra => Assert.True(barra.ComprimentoTotalCm <= 1200 + Precisao, $"{comprimento}: {barra}"));
        }

        [Fact]
        public void Ponto_de_insercao_fica_no_meio_da_barra()
        {
            var pontaComEncontro = new PontaLivre(AcrescimoCm: 5, CobrimentoCm: 3, DobraCm: 35);
            var barras = DivisorDeBarras.Dividir(3500, pontaComEncontro, Dobra10, 30, 1200, 100)
                .Concat(DivisorDeBarras.Dividir(600, pontaComEncontro, Dobra10, 30, 1200, 100));

            foreach (var barra in barras)
            {
                double a = barra.CompACm + (barra.TranspasseA ? 30 : -3);
                double b = barra.CompBCm + (barra.TranspasseB ? 30 : -3);
                Assert.Equal(a, b, Precisao);
            }
        }

        [Fact]
        public void Maximo_curto_tambem_divide()
        {
            var barras = Dividir(1000, minimo: 50).ToList();
            var curtas = DivisorDeBarras.Dividir(1000, Dobra10, Dobra10, 30, 300, 50);

            Assert.Single(barras);
            Assert.True(curtas.Count > 3);
            Assert.All(curtas, barra => Assert.True(barra.ComprimentoTotalCm <= 300 + Precisao));
        }
    }
}
