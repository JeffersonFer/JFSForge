using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Geometria;
using JFSForge.Core.PrimeiraFiada.Nos;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>Perímetro externo (Armador de Paredes: casos externos/internos). Plantas sintéticas em cm.</summary>
    public class PerimetroTests
    {
        private static EixoDeParede Parede(string id, double inicioX, double inicioY, double fimX, double fimY)
            => new(id, new Vetor2(inicioX, inicioY), new Vetor2(fimX, fimY), 14);

        private static IReadOnlySet<string> Externas(params EixoDeParede[] paredes)
            => DetectorDePerimetro.ParedesExternas(MontadorDeGrafo.Montar(paredes, new Tolerancias()));

        /// <summary>Retângulo 600 × 400 com as quatro paredes N, S, L, O.</summary>
        private static EixoDeParede[] Caixa(string prefixo = "", double x = 0, double y = 0) => new[]
        {
            Parede(prefixo + "S", x, y, x + 600, y),
            Parede(prefixo + "L", x + 600, y, x + 600, y + 400),
            Parede(prefixo + "N", x + 600, y + 400, x, y + 400),
            Parede(prefixo + "O", x, y + 400, x, y),
        };

        [Fact]
        public void Caixa_AsQuatroSaoExternas()
        {
            Assert.Equal(new[] { "L", "N", "O", "S" }, Externas(Caixa()).OrderBy(id => id));
        }

        [Fact]
        public void ParedeQueDivideACaixa_EInterna()
        {
            var externas = Externas(Caixa().Append(Parede("I", 300, 0, 300, 400)).ToArray());

            Assert.DoesNotContain("I", externas);
            Assert.Equal(4, externas.Count);
        }

        [Fact]
        public void ParedeQueAtravessaAsDuasFaces_EInterna_EAsAtravessadasSeguemExternas()
        {
            // S e N passam inteiras; a divisória I em T nas duas.
            var externas = Externas(Caixa().Append(Parede("I", 200, 0, 200, 400)).Append(Parede("J", 0, 200, 600, 200)).ToArray());

            Assert.DoesNotContain("I", externas);
            Assert.DoesNotContain("J", externas);
            Assert.Contains("S", externas);
            Assert.Contains("N", externas);
        }

        [Fact]
        public void PontaSoltaDentro_EInterna()
        {
            var externas = Externas(Caixa().Append(Parede("P", 300, 0, 300, 150)).ToArray());

            Assert.DoesNotContain("P", externas);
        }

        [Fact]
        public void PontaSoltaParaFora_EExterna()
        {
            var externas = Externas(Caixa().Append(Parede("M", 600, 200, 800, 200)).ToArray());

            Assert.Contains("M", externas);
        }

        [Fact]
        public void PlantaEmL_SoOContornoEExterno()
        {
            //  ┌──┐
            //  │  └──┐      Contorno: A B C D E F; interna I fecha o quadrado de baixo à esquerda.
            //  └─────┘
            var externas = Externas(
                Parede("A", 0, 0, 800, 0),
                Parede("B", 800, 0, 800, 300),
                Parede("C", 800, 300, 400, 300),
                Parede("D", 400, 300, 400, 700),
                Parede("E", 400, 700, 0, 700),
                Parede("F", 0, 700, 0, 0),
                Parede("I", 0, 300, 400, 300));

            Assert.Equal(new[] { "A", "B", "C", "D", "E", "F" }, externas.OrderBy(id => id));
        }

        [Fact]
        public void DuasCasasSeparadas_AsDuasTemPerimetro()
        {
            var externas = Externas(Caixa("a").Concat(Caixa("b", x: 1000)).ToArray());

            Assert.Equal(8, externas.Count);
        }

        [Fact]
        public void NucleoSoltoNoMeio_EInterno()
        {
            // Caixa grande com um quadradinho que não encosta nela.
            var nucleo = new[]
            {
                Parede("n1", 250, 150, 350, 150),
                Parede("n2", 350, 150, 350, 250),
                Parede("n3", 350, 250, 250, 250),
                Parede("n4", 250, 250, 250, 150),
            };
            var externas = Externas(Caixa().Concat(nucleo).ToArray());

            Assert.Equal(new[] { "L", "N", "O", "S" }, externas.OrderBy(id => id));
        }

        [Fact]
        public void ParedeSozinha_EExterna()
        {
            Assert.Contains("A", Externas(Parede("A", 0, 0, 300, 0)));
        }

        // ===== Faixas externas (armar só o trecho externo) =====

        private static IReadOnlyDictionary<string, IReadOnlyList<FaixaExterna>> Faixas(params EixoDeParede[] paredes)
            => DetectorDePerimetro.FaixasExternas(MontadorDeGrafo.Montar(paredes, new Tolerancias()));

        [Fact]
        public void Faixas_ParedeDoContorno_UmaFaixaDePontaAPonta()
        {
            var faixa = Assert.Single(Faixas(Caixa())["S"]);

            Assert.True(faixa.ParedeInteira);
            Assert.Equal(0, faixa.InicioCm, 1);
            Assert.Equal(600, faixa.FimCm, 1);
        }

        [Fact]
        public void Faixas_ParedeInternaNaoTemFaixa()
        {
            Assert.False(Faixas(Caixa().Append(Parede("I", 300, 0, 300, 400)).ToArray()).ContainsKey("I"));
        }

        [Fact]
        public void Faixas_ParedeParcialmenteExterna_SoOTrechoDoContorno()
        {
            // Planta em L em que a parede C segue para dentro depois do encontro com D (em x = 400).
            var faixas = Faixas(
                Parede("A", 0, 0, 800, 0),
                Parede("B", 800, 0, 800, 300),
                Parede("C", 800, 300, 0, 300),
                Parede("D", 400, 300, 400, 700),
                Parede("E", 400, 700, 0, 700),
                Parede("F", 0, 700, 0, 0));

            var faixa = Assert.Single(faixas["C"]);
            Assert.Equal(0, faixa.InicioCm, 1);
            Assert.Equal(400, faixa.FimCm, 1);
            Assert.True(faixa.NaPontaInicial);
            Assert.False(faixa.NaPontaFinal);
            Assert.Equal(new[] { "D" }, faixa.ParedesNasDivisas);
            Assert.True(Assert.Single(faixas["A"]).ParedeInteira);
            Assert.Empty(faixas["A"][0].ParedesNasDivisas);
        }

        [Fact]
        public void Faixas_ParedeQueAtravessaACaixa_DuasFaixasNasPontas()
        {
            // J sai 200 cm para cada lado da caixa: só os pedaços de fora são externos.
            var faixas = Faixas(Caixa().Append(Parede("J", -200, 200, 800, 200)).ToArray())["J"];

            Assert.Equal(2, faixas.Count);
            Assert.Equal((0, 200, true, false), (Math.Round(faixas[0].InicioCm), Math.Round(faixas[0].FimCm), faixas[0].NaPontaInicial, faixas[0].NaPontaFinal));
            Assert.Equal((800, 1000, false, true), (Math.Round(faixas[1].InicioCm), Math.Round(faixas[1].FimCm), faixas[1].NaPontaInicial, faixas[1].NaPontaFinal));
        }
    }
}
