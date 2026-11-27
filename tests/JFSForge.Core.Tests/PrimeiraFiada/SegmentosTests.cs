using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Geometria;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using JFSForge.Core.PrimeiraFiada.Nos;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>Etapa 3b: do grafo + decisão de quem passa até os segmentos e as peças. Plantas em cm, paredes de 14.</summary>
    public class SegmentosTests
    {
        private static EixoDeParede P(string id, double x0, double y0, double x1, double y1, double esp = 14, long ordem = 0)
            => new(id, new Vetor2(x0, y0), new Vetor2(x1, y1), esp, ordem);

        private static PlanoDaFiada Planejar(ConfiguracaoPrimeiraFiada? config, params EixoDeParede[] paredes)
            => PlanejadorDaPrimeiraFiada.Planejar(paredes, config ?? ConfiguracaoPrimeiraFiada.Fabrica());

        private static PlanoDaFiada Planejar(params EixoDeParede[] paredes) => Planejar(null, paredes);

        private static FiadaModulada FiadaDa(PlanoDaFiada plano, string paredeId)
            => plano.Fiadas.Single(f => f.Linha.Paredes.Contains(paredeId));

        private static void AssertSegmento(SegmentoPosicionado s, double inicio, double fim, TipoDePonta pIni, TipoDePonta pFim)
        {
            Assert.Equal(inicio, s.InicioNaLinhaCm, 6);
            Assert.Equal(fim, s.FimNaLinhaCm, 6);
            Assert.Equal(pIni, s.Segmento.PontaInicio);
            Assert.Equal(pFim, s.Segmento.PontaFim);
        }

        [Fact]
        public void Sala_HorizontaisPassamNosCantosEVerticaisParam()
        {
            var plano = Planejar(
                P("S", 0, 0, 500, 0), P("L", 500, 0, 500, 400),
                P("N", 500, 400, 0, 400), P("O", 0, 400, 0, 0));

            Assert.Equal(4, plano.Linhas.Count);

            var s = Assert.Single(FiadaDa(plano, "S").Entrada.Segmentos);
            AssertSegmento(s, -7, 507, TipoDePonta.Canto, TipoDePonta.Canto);

            var l = Assert.Single(FiadaDa(plano, "L").Entrada.Segmentos);
            AssertSegmento(l, 8, 392, TipoDePonta.Encontro, TipoDePonta.Encontro);

            var pecasS = FiadaDa(plano, "S").Pecas;
            Assert.Equal(34, pecasS[0].Peca.ComprimentoCm);
            Assert.Equal(34, pecasS[^1].Peca.ComprimentoCm);
            Assert.Equal(-7, pecasS[0].InicioNaLinhaCm, 6);

            Assert.All(plano.Fiadas, f => Assert.True(f.Completa));
        }

        [Fact]
        public void T_CabecaPassaComPecaDeTCentradaNoPe()
        {
            var plano = Planejar(P("A", 0, 0, 400, 0), P("B", 200, 0, 200, 300));

            var a = FiadaDa(plano, "A");
            var fixa = Assert.Single(a.Entrada.Fixas);
            Assert.Equal(54, fixa.Peca.ComprimentoCm);
            Assert.Equal(173, fixa.InicioNaLinhaCm, 6);

            Assert.Equal(2, a.Entrada.Segmentos.Count);
            AssertSegmento(a.Entrada.Segmentos[0], 0, 172, TipoDePonta.Livre, TipoDePonta.PecaFixa);
            AssertSegmento(a.Entrada.Segmentos[1], 228, 400, TipoDePonta.PecaFixa, TipoDePonta.Livre);

            var b = Assert.Single(FiadaDa(plano, "B").Entrada.Segmentos);
            AssertSegmento(b, 8, 300, TipoDePonta.Encontro, TipoDePonta.Livre);

            Assert.Contains(a.Pecas, p => p.Fixa && p.Peca.ComprimentoCm == 54 && p.ParedeId == "A");
        }

        [Fact]
        public void T_PePassaECortaACabeca()
        {
            var config = ConfiguracaoPrimeiraFiada.Fabrica();
            config.QuemPassa.T = RegraDoT.Pe;

            var plano = Planejar(config, P("A", 0, 0, 400, 0), P("B", 200, 0, 200, 300));

            var a = FiadaDa(plano, "A").Entrada;
            Assert.Empty(a.Fixas);
            Assert.Equal(2, a.Segmentos.Count);
            AssertSegmento(a.Segmentos[0], 0, 192, TipoDePonta.Livre, TipoDePonta.Encontro);
            AssertSegmento(a.Segmentos[1], 208, 400, TipoDePonta.Encontro, TipoDePonta.Livre);

            var b = Assert.Single(FiadaDa(plano, "B").Entrada.Segmentos);
            AssertSegmento(b, -7, 300, TipoDePonta.Canto, TipoDePonta.Livre);
        }

        [Fact]
        public void T_DeTresParedes_CabecaViraUmaLinhaSo()
        {
            var plano = Planejar(P("A1", 0, 0, 200, 0), P("A2", 200, 0, 400, 0), P("B", 200, 0, 200, 300));

            var cabeca = FiadaDa(plano, "A1");
            Assert.Contains("A2", cabeca.Linha.Paredes);
            Assert.Single(cabeca.Entrada.Fixas);
            Assert.Equal(400, cabeca.Linha.ComprimentoCm, 6);
        }

        [Fact]
        public void Continuacao_DuasParedesColinearesModuladasJuntas_ComDonosCertos()
        {
            var plano = Planejar(P("A", 0, 0, 200, 0), P("B", 200, 0, 400, 0));

            var fiada = Assert.Single(plano.Fiadas);
            var seg = Assert.Single(fiada.Entrada.Segmentos);
            AssertSegmento(seg, 0, 400, TipoDePonta.Livre, TipoDePonta.Livre);

            foreach (var p in fiada.Pecas)
                Assert.Equal(p.CentroNaLinhaCm < 200 ? "A" : "B", p.ParedeId);
        }

        [Fact]
        public void Cruz_HorizontalPassaEVerticalECortada()
        {
            var plano = Planejar(
                P("Lw", 0, 0, 200, 0), P("Le", 200, 0, 400, 0),
                P("S", 200, -200, 200, 0), P("N", 200, 0, 200, 200));

            Assert.Equal(2, plano.Linhas.Count);

            var horizontal = FiadaDa(plano, "Lw").Entrada;
            AssertSegmento(Assert.Single(horizontal.Segmentos), 0, 400, TipoDePonta.Livre, TipoDePonta.Livre);

            var vertical = FiadaDa(plano, "N").Entrada;
            Assert.Equal(2, vertical.Segmentos.Count);
            AssertSegmento(vertical.Segmentos[0], 0, 192, TipoDePonta.Livre, TipoDePonta.Encontro);
            AssertSegmento(vertical.Segmentos[1], 208, 400, TipoDePonta.Encontro, TipoDePonta.Livre);
        }

        [Fact]
        public void LObliquo_AsDuasParamNaFaceComAviso()
        {
            var ang = 60 * Math.PI / 180;
            var plano = Planejar(P("A", 0, 0, 300, 0), P("B", 0, 0, 200 * Math.Cos(ang), 200 * Math.Sin(ang)));

            var recuo = 8 / Math.Sin(ang);
            var a = Assert.Single(FiadaDa(plano, "A").Entrada.Segmentos);
            Assert.Equal(recuo, a.InicioNaLinhaCm, 6);
            Assert.Equal(TipoDePonta.Encontro, a.Segmento.PontaInicio);
            Assert.Contains(plano.Avisos, x => x.Contains("oblíquo"));
        }

        [Fact]
        public void PecaDeTQueNaoCabe_FicaSemPecaDeTComAviso()
        {
            // O pé está a 20 cm da ponta livre da cabeça: o 54 centrado sairia da parede.
            var plano = Planejar(P("A", 0, 0, 400, 0), P("B", 20, 0, 20, 300));

            var a = FiadaDa(plano, "A").Entrada;
            Assert.Empty(a.Fixas);
            AssertSegmento(Assert.Single(a.Segmentos), 0, 400, TipoDePonta.Livre, TipoDePonta.Livre);
            Assert.Contains(plano.Avisos, x => x.Contains("não cabe"));
        }

        [Fact]
        public void EspessuraSemLinhaDeBlocos_EhIgnoradaComAviso()
        {
            var plano = Planejar(P("A", 0, 0, 300, 0, esp: 11.5));

            Assert.Empty(plano.Fiadas);
            Assert.Contains(plano.Avisos, x => x.Contains("sem linha de blocos"));
        }

        [Fact]
        public void DecisaoPersonalizadaSubstituiARegra()
        {
            // Força a vertical a passar no canto, contra a regra "horizontal passa".
            var paredes = new[] { P("A", 0, 0, 300, 0), P("B", 0, 0, 0, 200) };
            var plano = PlanejadorDaPrimeiraFiada.Planejar(paredes, ConfiguracaoPrimeiraFiada.Fabrica(),
                no => no.Tipo == TipoDeNo.L ? new HashSet<string> { "B" } : new HashSet<string>());

            Assert.Equal(TipoDePonta.Encontro, Assert.Single(FiadaDa(plano, "A").Entrada.Segmentos).Segmento.PontaInicio);
            Assert.Equal(TipoDePonta.Canto, Assert.Single(FiadaDa(plano, "B").Entrada.Segmentos).Segmento.PontaInicio);
        }

        [Fact]
        public void RegraDoL_Desempate_ParedesA45Graus()
        {
            var d = 200 / Math.Sqrt(2);
            var paredes = new Dictionary<string, EixoDeParede>
            {
                ["velha"] = P("velha", 0, 0, d, d, ordem: 1),
                ["nova"] = P("nova", 0, 0, d, -d, ordem: 2),
            };
            var grafo = MontadorDeGrafo.Montar(paredes.Values, new Tolerancias());
            var canto = grafo.Nos.Single(n => n.Tipo == TipoDeNo.L);

            var regras = new RegrasDeQuemPassa();
            Assert.Equal(new[] { "velha" }, DecisaoDeQuemPassa.PorRegra(canto, paredes, regras));

            regras.Desempate = Desempate.MaisNova;
            Assert.Equal(new[] { "nova" }, DecisaoDeQuemPassa.PorRegra(canto, paredes, regras));
        }
    }
}
