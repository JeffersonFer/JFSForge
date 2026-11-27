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
        private static readonly Tolerancias Tol = new();

        private static EixoDeParede P(string id, double x0, double y0, double x1, double y1, double esp = 14)
            => new(id, new Vetor2(x0, y0), new Vetor2(x1, y1), esp);

        private static GrafoDeNos Montar(params EixoDeParede[] paredes) => MontadorDeGrafo.Montar(paredes, Tol);

        private static No NoEm(GrafoDeNos g, double x, double y)
            => g.Nos.Single(n => n.Posicao.DistanciaAte(new Vetor2(x, y)) < 0.5);

        [Fact]
        public void ParedeSolta_DuasPontasLivresEUmTrecho()
        {
            var g = Montar(P("A", 0, 0, 300, 0));

            Assert.Equal(2, g.Nos.Count);
            Assert.All(g.Nos, n => Assert.Equal(TipoDeNo.PontaLivre, n.Tipo));

            var trecho = Assert.Single(g.Trechos);
            Assert.Equal(300, trecho.ComprimentoCm, 6);
            Assert.Empty(g.Avisos);
        }

        [Fact]
        public void CantoL()
        {
            var g = Montar(P("A", 0, 0, 300, 0), P("B", 0, 0, 0, 200));

            var canto = NoEm(g, 0, 0);
            Assert.Equal(TipoDeNo.L, canto.Tipo);
            Assert.Equal(90, canto.AnguloGraus!.Value, 6);
            Assert.All(canto.Bracos, b => Assert.True(b.ParedeTermina));

            Assert.Equal(TipoDeNo.PontaLivre, NoEm(g, 300, 0).Tipo);
            Assert.Equal(TipoDeNo.PontaLivre, NoEm(g, 0, 200).Tipo);
            Assert.Equal(2, g.Trechos.Count);
        }

        [Fact]
        public void CantoL_ComParedeDesenhadaAteAFaceExternaENaoAteOEixo()
        {
            // A vai até a face externa de B (7 cm além do eixo); B para 7 cm antes do eixo de A.
            var g = Montar(P("A", -7, 0, 300, 0), P("B", 0, 7, 0, 200));

            var canto = NoEm(g, 0, 0);
            Assert.Equal(TipoDeNo.L, canto.Tipo);

            // Os trechos começam no cruzamento dos eixos, não na ponta desenhada.
            Assert.Equal(7, g.TrechosDaParede("A").Single().InicioCm, 6);
            Assert.Equal(-7, g.TrechosDaParede("B").Single().InicioCm, 6);
        }

        [Fact]
        public void T_CabecaContinuaComDoisTrechos()
        {
            var g = Montar(P("A", 0, 0, 400, 0), P("B", 200, 0, 200, 300));

            var t = NoEm(g, 200, 0);
            Assert.Equal(TipoDeNo.T, t.Tipo);
            Assert.Equal(new[] { "A" }, t.Cabeca);
            Assert.Equal("B", t.Pe);
            Assert.Equal(3, t.Bracos.Count);

            var trechosA = g.TrechosDaParede("A");
            Assert.Equal(2, trechosA.Count);
            Assert.Equal(200, trechosA[0].FimCm, 6);
            Assert.Equal(200, trechosA[1].InicioCm, 6);
        }

        [Fact]
        public void T_ComPeParadoNaFaceDaCabeca()
        {
            // B começa na face de A (y = 7), não no eixo: antes isso virava ponta livre.
            var g = Montar(P("A", 0, 0, 400, 0), P("B", 200, 7, 200, 300));

            var t = NoEm(g, 200, 0);
            Assert.Equal(TipoDeNo.T, t.Tipo);
            Assert.Equal("B", t.Pe);
            Assert.DoesNotContain(g.Nos, n => n.Tipo == TipoDeNo.PontaLivre && n.Posicao.DistanciaAte(new Vetor2(200, 7)) < 1);
        }

        [Fact]
        public void T_FormadoPorTresParedesQueTerminamNoMesmoPonto()
        {
            var g = Montar(P("A1", 0, 0, 200, 0), P("A2", 200, 0, 400, 0), P("B", 200, 0, 200, 300));

            var t = NoEm(g, 200, 0);
            Assert.Equal(TipoDeNo.T, t.Tipo);
            Assert.Equal(new[] { "A1", "A2" }, t.Cabeca.OrderBy(x => x));
            Assert.Equal("B", t.Pe);
        }

        [Fact]
        public void Cruz_DuasParedesQueAtravessam()
        {
            var g = Montar(P("A", 0, 0, 400, 0), P("B", 200, -200, 200, 200));

            var cruz = NoEm(g, 200, 0);
            Assert.Equal(TipoDeNo.Cruz, cruz.Tipo);
            Assert.Equal(4, cruz.Bracos.Count);
            Assert.All(cruz.Bracos, b => Assert.False(b.ParedeTermina));
            Assert.Equal(2, g.TrechosDaParede("A").Count);
            Assert.Equal(2, g.TrechosDaParede("B").Count);
        }

        [Fact]
        public void Cruz_QuatroParedesQueTerminamNoCentro()
        {
            // Antes isso virava quatro cantos; agora é uma cruz só.
            var g = Montar(
                P("L", 0, 0, 200, 0), P("R", 200, 0, 400, 0),
                P("S", 200, -200, 200, 0), P("N", 200, 0, 200, 200));

            var cruz = NoEm(g, 200, 0);
            Assert.Equal(TipoDeNo.Cruz, cruz.Tipo);
            Assert.All(cruz.Bracos, b => Assert.True(b.ParedeTermina));
            Assert.Single(g.Nos, n => n.Tipo == TipoDeNo.Cruz);
        }

        [Fact]
        public void Continuacao_ParedeDivididaEmDoisTrechosColineares()
        {
            var g = Montar(P("A", 0, 0, 200, 0), P("B", 200, 0, 400, 0));

            var emenda = NoEm(g, 200, 0);
            Assert.Equal(TipoDeNo.Continuacao, emenda.Tipo);
            Assert.Equal(180, emenda.AnguloGraus!.Value, 6);
            Assert.Empty(g.Avisos);
        }

        [Fact]
        public void LObliquo()
        {
            var angulo = 60 * Math.PI / 180;
            var g = Montar(P("A", 0, 0, 300, 0), P("B", 0, 0, 200 * Math.Cos(angulo), 200 * Math.Sin(angulo)));

            var no = NoEm(g, 0, 0);
            Assert.Equal(TipoDeNo.LObliquo, no.Tipo);
            Assert.Equal(60, no.AnguloGraus!.Value, 3);
        }

        [Fact]
        public void TObliquo()
        {
            var angulo = 70 * Math.PI / 180;
            var g = Montar(P("A", 0, 0, 400, 0), P("B", 200, 0, 200 + 200 * Math.Cos(angulo), 200 * Math.Sin(angulo)));

            var no = NoEm(g, 200, 0);
            Assert.Equal(TipoDeNo.TObliquo, no.Tipo);
            Assert.Equal("B", no.Pe);
        }

        [Fact]
        public void PequenoDesvioDeAnguloAindaEhL()
        {
            // 0,3° de desvio fica dentro da tolerância de fábrica (0,5°).
            var desvio = 0.3 * Math.PI / 180;
            var g = Montar(P("A", 0, 0, 300, 0), P("B", 0, 0, -200 * Math.Sin(desvio), 200 * Math.Cos(desvio)));

            Assert.Equal(TipoDeNo.L, NoEm(g, 0, 0).Tipo);
        }

        [Fact]
        public void ParedeQueNaoChegaAEncostar_ViraPontaLivre()
        {
            // B para 20 cm do eixo de A: mais que meia espessura (7) + folga (3).
            var g = Montar(P("A", 0, 0, 400, 0), P("B", 200, 20, 200, 300));

            Assert.Equal(TipoDeNo.PontaLivre, NoEm(g, 200, 20).Tipo);
            Assert.Single(g.TrechosDaParede("A"));
        }

        [Fact]
        public void Sala_QuatroCantos()
        {
            var g = Montar(
                P("S", 0, 0, 500, 0), P("L", 500, 0, 500, 400),
                P("N", 500, 400, 0, 400), P("O", 0, 400, 0, 0));

            Assert.Equal(4, g.Nos.Count);
            Assert.All(g.Nos, n => Assert.Equal(TipoDeNo.L, n.Tipo));
            Assert.Equal(4, g.Trechos.Count);
        }

        [Fact]
        public void PontasQuaseCoincidentesSaoAgrupadasNumNo()
        {
            // Pontas a 1 cm uma da outra (dentro do agrupamento de 3 cm).
            var g = Montar(P("A", 0, 0, 200, 0), P("B", 201, 0, 400, 0));

            Assert.Equal(TipoDeNo.Continuacao, g.Nos.Single(n => n.Bracos.Count == 2).Tipo);
        }

        [Fact]
        public void ParedesSobrepostasGeramAviso()
        {
            var g = Montar(P("A", 0, 0, 300, 0), P("B", 200, 0, 500, 0));

            Assert.Contains(g.Avisos, a => a.Contains("sobrepostas"));
        }

        [Fact]
        public void CincoBracosEhIrregularComAviso()
        {
            var diag = 200 / Math.Sqrt(2);
            var g = Montar(
                P("A", 0, 0, 400, 0), P("B", 200, -200, 200, 200),
                P("C", 200, 0, 200 + diag, diag));

            var no = NoEm(g, 200, 0);
            Assert.Equal(TipoDeNo.Irregular, no.Tipo);
            Assert.Contains(g.Avisos, a => a.Contains("irregular"));
        }

        [Fact]
        public void ParedeDe19_UsaAMeiaEspessuraDelaNaFolga()
        {
            // Pé de 14 parado na face de uma cabeça de 19 (9,5 cm do eixo).
            var g = Montar(P("A", 0, 0, 400, 0, esp: 19), P("B", 200, 9.5, 200, 300));

            Assert.Equal(TipoDeNo.T, NoEm(g, 200, 0).Tipo);
        }

        [Fact]
        public void IdsRepetidosSaoRejeitados()
        {
            Assert.Throws<ArgumentException>(() => Montar(P("A", 0, 0, 100, 0), P("A", 0, 0, 0, 100)));
        }
    }
}
