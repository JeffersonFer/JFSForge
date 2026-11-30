using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Geometria;
using JFSForge.Core.PrimeiraFiada.Nos;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>
    /// Plantas sintéticas em cm. Paredes de 14 cm salvo indicação. Tolerâncias de fábrica.
    /// </summary>
    public class GrafoDeNosTests
    {
        private static readonly Tolerancias ToleranciasDeFabrica = new();

        private static EixoDeParede Parede(string id, double inicioX, double inicioY, double fimX, double fimY, double espessura = 14)
            => new(id, new Vetor2(inicioX, inicioY), new Vetor2(fimX, fimY), espessura);

        private static GrafoDeNos Montar(params EixoDeParede[] paredes) => MontadorDeGrafo.Montar(paredes, ToleranciasDeFabrica);

        private static No NoEm(GrafoDeNos grafo, double x, double y)
            => grafo.Nos.Single(no => no.Posicao.DistanciaAte(new Vetor2(x, y)) < 0.5);

        [Fact]
        public void ParedeSolta_DuasPontasLivresEUmTrecho()
        {
            var grafo = Montar(Parede("A", 0, 0, 300, 0));

            Assert.Equal(2, grafo.Nos.Count);
            Assert.All(grafo.Nos, no => Assert.Equal(TipoDeNo.PontaLivre, no.Tipo));

            var trecho = Assert.Single(grafo.Trechos);
            Assert.Equal(300, trecho.ComprimentoCm, 6);
            Assert.Empty(grafo.Avisos);
        }

        [Fact]
        public void CantoL()
        {
            var grafo = Montar(Parede("A", 0, 0, 300, 0), Parede("B", 0, 0, 0, 200));

            var canto = NoEm(grafo, 0, 0);
            Assert.Equal(TipoDeNo.L, canto.Tipo);
            Assert.Equal(90, canto.AnguloGraus!.Value, 6);
            Assert.All(canto.Bracos, braco => Assert.True(braco.ParedeTermina));

            Assert.Equal(TipoDeNo.PontaLivre, NoEm(grafo, 300, 0).Tipo);
            Assert.Equal(TipoDeNo.PontaLivre, NoEm(grafo, 0, 200).Tipo);
            Assert.Equal(2, grafo.Trechos.Count);
        }

        [Fact]
        public void CantoL_ComParedeDesenhadaAteAFaceExternaENaoAteOEixo()
        {
            // A vai até a face externa de B (7 cm além do eixo); B para 7 cm antes do eixo de A.
            var grafo = Montar(Parede("A", -7, 0, 300, 0), Parede("B", 0, 7, 0, 200));

            var canto = NoEm(grafo, 0, 0);
            Assert.Equal(TipoDeNo.L, canto.Tipo);

            // Os trechos começam no cruzamento dos eixos, não na ponta desenhada.
            Assert.Equal(7, grafo.TrechosDaParede("A").Single().InicioCm, 6);
            Assert.Equal(-7, grafo.TrechosDaParede("B").Single().InicioCm, 6);
        }

        [Fact]
        public void T_CabecaContinuaComDoisTrechos()
        {
            var grafo = Montar(Parede("A", 0, 0, 400, 0), Parede("B", 200, 0, 200, 300));

            var noDoT = NoEm(grafo, 200, 0);
            Assert.Equal(TipoDeNo.T, noDoT.Tipo);
            Assert.Equal(new[] { "A" }, noDoT.Cabeca);
            Assert.Equal("B", noDoT.Pe);
            Assert.Equal(3, noDoT.Bracos.Count);

            var trechosDeA = grafo.TrechosDaParede("A");
            Assert.Equal(2, trechosDeA.Count);
            Assert.Equal(200, trechosDeA[0].FimCm, 6);
            Assert.Equal(200, trechosDeA[1].InicioCm, 6);
        }

        [Fact]
        public void T_ComPeParadoNaFaceDaCabeca()
        {
            // B começa na face de A (y = 7), não no eixo: antes isso virava ponta livre.
            var grafo = Montar(Parede("A", 0, 0, 400, 0), Parede("B", 200, 7, 200, 300));

            var noDoT = NoEm(grafo, 200, 0);
            Assert.Equal(TipoDeNo.T, noDoT.Tipo);
            Assert.Equal("B", noDoT.Pe);
            Assert.DoesNotContain(grafo.Nos, no => no.Tipo == TipoDeNo.PontaLivre && no.Posicao.DistanciaAte(new Vetor2(200, 7)) < 1);
        }

        [Fact]
        public void T_FormadoPorTresParedesQueTerminamNoMesmoPonto()
        {
            var grafo = Montar(Parede("A1", 0, 0, 200, 0), Parede("A2", 200, 0, 400, 0), Parede("B", 200, 0, 200, 300));

            var noDoT = NoEm(grafo, 200, 0);
            Assert.Equal(TipoDeNo.T, noDoT.Tipo);
            Assert.Equal(new[] { "A1", "A2" }, noDoT.Cabeca.OrderBy(paredeId => paredeId));
            Assert.Equal("B", noDoT.Pe);
        }

        [Fact]
        public void Cruz_DuasParedesQueAtravessam()
        {
            var grafo = Montar(Parede("A", 0, 0, 400, 0), Parede("B", 200, -200, 200, 200));

            var cruzamento = NoEm(grafo, 200, 0);
            Assert.Equal(TipoDeNo.Cruz, cruzamento.Tipo);
            Assert.Equal(4, cruzamento.Bracos.Count);
            Assert.All(cruzamento.Bracos, braco => Assert.False(braco.ParedeTermina));
            Assert.Equal(2, grafo.TrechosDaParede("A").Count);
            Assert.Equal(2, grafo.TrechosDaParede("B").Count);
        }

        [Fact]
        public void Cruz_QuatroParedesQueTerminamNoCentro()
        {
            // Antes isso virava quatro cantos; agora é uma cruz só.
            var grafo = Montar(
                Parede("Oeste", 0, 0, 200, 0), Parede("Leste", 200, 0, 400, 0),
                Parede("Sul", 200, -200, 200, 0), Parede("Norte", 200, 0, 200, 200));

            var cruzamento = NoEm(grafo, 200, 0);
            Assert.Equal(TipoDeNo.Cruz, cruzamento.Tipo);
            Assert.All(cruzamento.Bracos, braco => Assert.True(braco.ParedeTermina));
            Assert.Single(grafo.Nos, no => no.Tipo == TipoDeNo.Cruz);
        }

        [Fact]
        public void Continuacao_ParedeDivididaEmDoisTrechosColineares()
        {
            var grafo = Montar(Parede("A", 0, 0, 200, 0), Parede("B", 200, 0, 400, 0));

            var emenda = NoEm(grafo, 200, 0);
            Assert.Equal(TipoDeNo.Continuacao, emenda.Tipo);
            Assert.Equal(180, emenda.AnguloGraus!.Value, 6);
            Assert.Empty(grafo.Avisos);
        }

        [Fact]
        public void LObliquo()
        {
            var anguloEmRadianos = 60 * Math.PI / 180;
            var grafo = Montar(Parede("A", 0, 0, 300, 0), Parede("B", 0, 0, 200 * Math.Cos(anguloEmRadianos), 200 * Math.Sin(anguloEmRadianos)));

            var canto = NoEm(grafo, 0, 0);
            Assert.Equal(TipoDeNo.LObliquo, canto.Tipo);
            Assert.Equal(60, canto.AnguloGraus!.Value, 3);
        }

        [Fact]
        public void TObliquo()
        {
            var anguloEmRadianos = 70 * Math.PI / 180;
            var grafo = Montar(Parede("A", 0, 0, 400, 0),
                               Parede("B", 200, 0, 200 + 200 * Math.Cos(anguloEmRadianos), 200 * Math.Sin(anguloEmRadianos)));

            var noDoT = NoEm(grafo, 200, 0);
            Assert.Equal(TipoDeNo.TObliquo, noDoT.Tipo);
            Assert.Equal("B", noDoT.Pe);
        }

        [Fact]
        public void PequenoDesvioDeAnguloAindaEhL()
        {
            // 0,3° de desvio fica dentro da tolerância de fábrica (0,5°).
            var desvioEmRadianos = 0.3 * Math.PI / 180;
            var grafo = Montar(Parede("A", 0, 0, 300, 0), Parede("B", 0, 0, -200 * Math.Sin(desvioEmRadianos), 200 * Math.Cos(desvioEmRadianos)));

            Assert.Equal(TipoDeNo.L, NoEm(grafo, 0, 0).Tipo);
        }

        [Fact]
        public void ParedeQueNaoChegaAEncostar_ViraPontaLivre()
        {
            // B para 20 cm do eixo de A: mais que meia espessura (7) + folga (3).
            var grafo = Montar(Parede("A", 0, 0, 400, 0), Parede("B", 200, 20, 200, 300));

            Assert.Equal(TipoDeNo.PontaLivre, NoEm(grafo, 200, 20).Tipo);
            Assert.Single(grafo.TrechosDaParede("A"));
        }

        [Fact]
        public void Sala_QuatroCantos()
        {
            var grafo = Montar(
                Parede("Sul", 0, 0, 500, 0), Parede("Leste", 500, 0, 500, 400),
                Parede("Norte", 500, 400, 0, 400), Parede("Oeste", 0, 400, 0, 0));

            Assert.Equal(4, grafo.Nos.Count);
            Assert.All(grafo.Nos, no => Assert.Equal(TipoDeNo.L, no.Tipo));
            Assert.Equal(4, grafo.Trechos.Count);
        }

        [Fact]
        public void PontasQuaseCoincidentesSaoAgrupadasNumNo()
        {
            // Pontas a 1 cm uma da outra (dentro do agrupamento de 3 cm).
            var grafo = Montar(Parede("A", 0, 0, 200, 0), Parede("B", 201, 0, 400, 0));

            Assert.Equal(TipoDeNo.Continuacao, grafo.Nos.Single(no => no.Bracos.Count == 2).Tipo);
        }

        [Fact]
        public void ParedesSobrepostasGeramAviso()
        {
            var grafo = Montar(Parede("A", 0, 0, 300, 0), Parede("B", 200, 0, 500, 0));

            Assert.Contains(grafo.Avisos, aviso => aviso.Contains("sobrepostas"));
        }

        [Fact]
        public void CincoBracosEhIrregularComAviso()
        {
            var catetoDaDiagonal = 200 / Math.Sqrt(2);
            var grafo = Montar(
                Parede("A", 0, 0, 400, 0), Parede("B", 200, -200, 200, 200),
                Parede("C", 200, 0, 200 + catetoDaDiagonal, catetoDaDiagonal));

            var no = NoEm(grafo, 200, 0);
            Assert.Equal(TipoDeNo.Irregular, no.Tipo);
            Assert.Contains(grafo.Avisos, aviso => aviso.Contains("irregular"));
        }

        [Fact]
        public void ParedeDe19_UsaAMeiaEspessuraDelaNaFolga()
        {
            // Pé de 14 parado na face de uma cabeça de 19 (9,5 cm do eixo).
            var grafo = Montar(Parede("A", 0, 0, 400, 0, espessura: 19), Parede("B", 200, 9.5, 200, 300));

            Assert.Equal(TipoDeNo.T, NoEm(grafo, 200, 0).Tipo);
        }

        [Fact]
        public void IdsRepetidosSaoRejeitados()
        {
            Assert.Throws<ArgumentException>(() => Montar(Parede("A", 0, 0, 100, 0), Parede("A", 0, 0, 0, 100)));
        }
    }
}
