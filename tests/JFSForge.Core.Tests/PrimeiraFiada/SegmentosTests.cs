using JFSForge.Core.PrimeiraFiada.Regras.QuemPassa;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Geometria;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using JFSForge.Core.PrimeiraFiada.Nos;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>Etapa 3b: do grafo + decisão de quem passa até os segmentos e as peças. Plantas em cm, paredes de 14.</summary>
    public class SegmentosTests
    {
        private static EixoDeParede Parede(string id, double inicioX, double inicioY, double fimX, double fimY,
                                           double espessura = 14, long ordem = 0)
            => new(id, new Vetor2(inicioX, inicioY), new Vetor2(fimX, fimY), espessura, ordem);

        private static PlanoDaFiada Planejar(ConfiguracaoPrimeiraFiada? configuracao, params EixoDeParede[] paredes)
            => PlanejadorDaPrimeiraFiada.Planejar(paredes, configuracao ?? ConfiguracaoPrimeiraFiada.Fabrica());

        private static PlanoDaFiada Planejar(params EixoDeParede[] paredes) => Planejar(null, paredes);

        private static FiadaModulada FiadaDaParede(PlanoDaFiada plano, string paredeId)
            => plano.Fiadas.Single(fiada => fiada.Linha.Paredes.Contains(paredeId));

        private static void ConferirSegmento(SegmentoPosicionado segmento, double inicioEsperado, double fimEsperado,
                                             TipoDePonta pontaDoInicioEsperada, TipoDePonta pontaDoFimEsperada)
        {
            Assert.Equal(inicioEsperado, segmento.InicioNaLinhaCm, 6);
            Assert.Equal(fimEsperado, segmento.FimNaLinhaCm, 6);
            Assert.Equal(pontaDoInicioEsperada, segmento.Segmento.PontaInicio);
            Assert.Equal(pontaDoFimEsperada, segmento.Segmento.PontaFim);
        }

        [Fact]
        public void Sala_HorizontaisPassamNosCantosEVerticaisParam()
        {
            var plano = Planejar(
                Parede("Sul", 0, 0, 500, 0), Parede("Leste", 500, 0, 500, 400),
                Parede("Norte", 500, 400, 0, 400), Parede("Oeste", 0, 400, 0, 0));

            Assert.Equal(4, plano.Linhas.Count);

            var segmentoDoSul = Assert.Single(FiadaDaParede(plano, "Sul").Entrada.Segmentos);
            ConferirSegmento(segmentoDoSul, -7, 507, TipoDePonta.Canto, TipoDePonta.Canto);

            var segmentoDoLeste = Assert.Single(FiadaDaParede(plano, "Leste").Entrada.Segmentos);
            ConferirSegmento(segmentoDoLeste, 8, 392, TipoDePonta.Encontro, TipoDePonta.Encontro);

            var pecasDoSul = FiadaDaParede(plano, "Sul").Pecas;
            Assert.Contains(pecasDoSul[0].Peca.ComprimentoCm, new[] { 34, 39, 54 }); // peças aceitas na quina (linha 14)
            Assert.Contains(pecasDoSul[^1].Peca.ComprimentoCm, new[] { 34, 39, 54 });
            Assert.Equal(-7, pecasDoSul[0].InicioNaLinhaCm, 6);

            Assert.All(plano.Fiadas, fiada => Assert.True(fiada.Completa));
        }

        [Fact]
        public void T_CabecaPassaComPecaDeTCentradaNoPe()
        {
            var plano = Planejar(Parede("A", 0, 0, 400, 0), Parede("B", 200, 0, 200, 300));

            var cabeca = FiadaDaParede(plano, "A");
            var pecaFixa = Assert.Single(cabeca.Entrada.Fixas);
            Assert.Equal(54, pecaFixa.Peca.ComprimentoCm);
            Assert.Equal(173, pecaFixa.InicioNaLinhaCm, 6);

            Assert.Equal(2, cabeca.Entrada.Segmentos.Count);
            ConferirSegmento(cabeca.Entrada.Segmentos[0], 0, 172, TipoDePonta.Livre, TipoDePonta.PecaFixa);
            ConferirSegmento(cabeca.Entrada.Segmentos[1], 228, 400, TipoDePonta.PecaFixa, TipoDePonta.Livre);

            var segmentoDoPe = Assert.Single(FiadaDaParede(plano, "B").Entrada.Segmentos);
            ConferirSegmento(segmentoDoPe, 8, 300, TipoDePonta.Encontro, TipoDePonta.Livre);

            Assert.Contains(cabeca.Pecas, peca => peca.Fixa && peca.Peca.ComprimentoCm == 54 && peca.ParedeId == "A");
        }

        [Fact]
        public void T_PePassaECortaACabeca()
        {
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            configuracao.QuemPassa.T = RegraDoT.Pe;

            var plano = Planejar(configuracao, Parede("A", 0, 0, 400, 0), Parede("B", 200, 0, 200, 300));

            var cabeca = FiadaDaParede(plano, "A").Entrada;
            Assert.Empty(cabeca.Fixas);
            Assert.Equal(2, cabeca.Segmentos.Count);
            ConferirSegmento(cabeca.Segmentos[0], 0, 192, TipoDePonta.Livre, TipoDePonta.Encontro);
            ConferirSegmento(cabeca.Segmentos[1], 208, 400, TipoDePonta.Encontro, TipoDePonta.Livre);

            var segmentoDoPe = Assert.Single(FiadaDaParede(plano, "B").Entrada.Segmentos);
            ConferirSegmento(segmentoDoPe, -7, 300, TipoDePonta.Canto, TipoDePonta.Livre);
        }

        [Fact]
        public void T_DeTresParedes_CabecaViraUmaLinhaSo()
        {
            var plano = Planejar(Parede("A1", 0, 0, 200, 0), Parede("A2", 200, 0, 400, 0), Parede("B", 200, 0, 200, 300));

            var cabeca = FiadaDaParede(plano, "A1");
            Assert.Contains("A2", cabeca.Linha.Paredes);
            Assert.Single(cabeca.Entrada.Fixas);
            Assert.Equal(400, cabeca.Linha.ComprimentoCm, 6);
        }

        [Fact]
        public void Continuacao_DuasParedesColinearesModuladasJuntas_ComDonosCertos()
        {
            var plano = Planejar(Parede("A", 0, 0, 200, 0), Parede("B", 200, 0, 400, 0));

            var fiada = Assert.Single(plano.Fiadas);
            var segmento = Assert.Single(fiada.Entrada.Segmentos);
            ConferirSegmento(segmento, 0, 400, TipoDePonta.Livre, TipoDePonta.Livre);

            foreach (var peca in fiada.Pecas)
                Assert.Equal(peca.CentroNaLinhaCm < 200 ? "A" : "B", peca.ParedeId);
        }

        [Fact]
        public void Cruz_HorizontalPassaComO54EVerticalECortada()
        {
            var plano = Planejar(
                Parede("Oeste", 0, 0, 200, 0), Parede("Leste", 200, 0, 400, 0),
                Parede("Sul", 200, -200, 200, 0), Parede("Norte", 200, 0, 200, 200));

            Assert.Equal(2, plano.Linhas.Count);

            // A parede que passa leva o 54 centrado no cruzamento (como no T): 200 ± 27, com junta de 1 de cada lado.
            var horizontal = FiadaDaParede(plano, "Oeste").Entrada;
            Assert.Equal(2, horizontal.Segmentos.Count);
            ConferirSegmento(horizontal.Segmentos[0], 0, 172, TipoDePonta.Livre, TipoDePonta.PecaFixa);
            ConferirSegmento(horizontal.Segmentos[1], 228, 400, TipoDePonta.PecaFixa, TipoDePonta.Livre);
            Assert.Equal(54, Assert.Single(horizontal.Fixas).Peca.ComprimentoCm);

            var vertical = FiadaDaParede(plano, "Norte").Entrada;
            Assert.Equal(2, vertical.Segmentos.Count);
            ConferirSegmento(vertical.Segmentos[0], 0, 192, TipoDePonta.Livre, TipoDePonta.Encontro);
            ConferirSegmento(vertical.Segmentos[1], 208, 400, TipoDePonta.Encontro, TipoDePonta.Livre);
        }

        [Fact]
        public void LObliquo_AsDuasParamNaFaceComAviso()
        {
            var anguloEmRadianos = 60 * Math.PI / 180;
            var plano = Planejar(Parede("A", 0, 0, 300, 0),
                                 Parede("B", 0, 0, 200 * Math.Cos(anguloEmRadianos), 200 * Math.Sin(anguloEmRadianos)));

            var recuoEsperado = (7 + 1) / Math.Sin(anguloEmRadianos);
            var segmentoDeA = Assert.Single(FiadaDaParede(plano, "A").Entrada.Segmentos);
            Assert.Equal(recuoEsperado, segmentoDeA.InicioNaLinhaCm, 6);
            Assert.Equal(TipoDePonta.Encontro, segmentoDeA.Segmento.PontaInicio);
            Assert.Contains(plano.Avisos, aviso => aviso.Contains("oblíquo"));
        }

        [Fact]
        public void PecaDeTQueNaoCabe_FicaSemPecaDeTComAviso()
        {
            // O pé está a 20 cm da ponta livre da cabeça: o 54 centrado sairia da parede.
            var plano = Planejar(Parede("A", 0, 0, 400, 0), Parede("B", 20, 0, 20, 300));

            var cabeca = FiadaDaParede(plano, "A").Entrada;
            Assert.Empty(cabeca.Fixas);
            ConferirSegmento(Assert.Single(cabeca.Segmentos), 0, 400, TipoDePonta.Livre, TipoDePonta.Livre);
            Assert.Contains(plano.Avisos, aviso => aviso.Contains("não cabe"));
        }

        [Fact]
        public void EspessuraSemLinhaDeBlocos_EhIgnoradaComAviso()
        {
            var plano = Planejar(Parede("A", 0, 0, 300, 0, espessura: 11.5));

            Assert.Empty(plano.Fiadas);
            Assert.Contains(plano.Avisos, aviso => aviso.Contains("sem linha de blocos"));
        }

        [Fact]
        public void DecisaoPersonalizadaSubstituiARegra()
        {
            // Força a vertical a passar no canto, contra a regra "horizontal passa".
            var paredes = new[] { Parede("A", 0, 0, 300, 0), Parede("B", 0, 0, 0, 200) };
            var plano = PlanejadorDaPrimeiraFiada.Planejar(paredes, ConfiguracaoPrimeiraFiada.Fabrica(),
                no => no.Tipo == TipoDeNo.L ? new HashSet<string> { "B" } : new HashSet<string>());

            Assert.Equal(TipoDePonta.Encontro, Assert.Single(FiadaDaParede(plano, "A").Entrada.Segmentos).Segmento.PontaInicio);
            Assert.Equal(TipoDePonta.Canto, Assert.Single(FiadaDaParede(plano, "B").Entrada.Segmentos).Segmento.PontaInicio);
        }

        [Fact]
        public void RegraDoL_Desempate_ParedesA45Graus()
        {
            var catetoDaDiagonal = 200 / Math.Sqrt(2);
            var paredes = new Dictionary<string, EixoDeParede>
            {
                ["antiga"] = Parede("antiga", 0, 0, catetoDaDiagonal, catetoDaDiagonal, ordem: 1),
                ["nova"] = Parede("nova", 0, 0, catetoDaDiagonal, -catetoDaDiagonal, ordem: 2),
            };
            var grafo = MontadorDeGrafo.Montar(paredes.Values, new Tolerancias());
            var canto = grafo.Nos.Single(no => no.Tipo == TipoDeNo.L);

            var regras = new RegrasDeQuemPassa();
            Assert.Equal(new[] { "antiga" }, DecisaoDeQuemPassa.PorRegra(canto, paredes, regras));

            regras.Desempate = Desempate.MaisNova;
            Assert.Equal(new[] { "nova" }, DecisaoDeQuemPassa.PorRegra(canto, paredes, regras));
        }
    }
}
