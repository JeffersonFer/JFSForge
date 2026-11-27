using JFSForge.Core.PrimeiraFiada.Aberturas;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using JFSForge.Core.PrimeiraFiada.Nos;
using JFSForge.Core.PrimeiraFiada.Regras;
using Xunit;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>D17, etapa B: aberturas chegam ao segmento e o PosicaoNoTrecho mede cada batente.</summary>
    public class BatentesTests
    {
        private static readonly LinhaDeBlocos BlocosDe14 = RegistroDeLinhas.PorId(Linha14.Id)!;

        private static Candidato SoInteiros(double comprimento, params VaoNoSegmento[] vaos)
        {
            var segmento = new SegmentoDeModulacao(BlocosDe14, comprimento, TipoDePonta.Encontro, TipoDePonta.Encontro, "teste", vaos: vaos);
            var inteiro = BlocosDe14.Principal(PapelPeca.Inteiro)!;
            var quantidade = (int)Math.Round((comprimento + BlocosDe14.JuntaCm) / (inteiro.ComprimentoCm + BlocosDe14.JuntaCm));
            return new Candidato(segmento, Enumerable.Repeat(inteiro, quantidade).ToList());
        }

        private static VaoNoSegmento Porta(double inicio, double fim) => new("p", TipoDeAbertura.Porta, inicio, fim, 0, 210);

        [Fact]
        public void BlocosAtravessandoOsDoisBatentes_SobraMedidaPeloLadoDeFora()
        {
            // 39 a cada 40 cm: peças em 80–119 e 160–199 cruzam os batentes 100 e 190.
            var batentes = PosicaoNoTrecho.Batentes(SoInteiros(279, Porta(100, 190)));

            var doInicio = batentes.Single(batente => batente.LadoDoInicioDoVao);
            Assert.Equal(EncontroComOBatente.Atravessando, doInicio.Encontro);
            Assert.Equal(2, doInicio.IndiceDaPeca);
            Assert.Equal(20, doInicio.SobraForaCm, 6);

            var doFim = batentes.Single(batente => !batente.LadoDoInicioDoVao);
            Assert.Equal(EncontroComOBatente.Atravessando, doFim.Encontro);
            Assert.Equal(4, doFim.IndiceDaPeca);
            Assert.Equal(9, doFim.SobraForaCm, 6);
            Assert.Equal(89, doFim.ZonaDeForaCm, 6);
        }

        [Fact]
        public void JuntaNoBatente_PecaFaceando()
        {
            // Batente em 80: a peça 40–79 termina nele (a junta 79–80 fica no batente).
            var doInicio = PosicaoNoTrecho.Batentes(SoInteiros(279, Porta(80, 160))).Single(batente => batente.LadoDoInicioDoVao);

            Assert.Equal(EncontroComOBatente.Faceando, doInicio.Encontro);
            Assert.Equal(1, doInicio.IndiceDaPeca);
            Assert.Equal(39, doInicio.SobraForaCm, 6);
        }

        [Fact]
        public void VaoColadoNoNo_ZonaMenorQueMeioBloco()
        {
            var doInicio = PosicaoNoTrecho.Batentes(SoInteiros(279, Porta(5, 96))).Single(batente => batente.LadoDoInicioDoVao);

            Assert.Equal(EncontroComOBatente.VaoPertoDoNo, doInicio.Encontro);
            Assert.Null(doInicio.IndiceDaPeca);
            Assert.Equal(5, doInicio.ZonaDeForaCm, 6);
        }

        [Fact]
        public void PecaInteiraDentroDoVao_EReconhecida()
        {
            var candidato = SoInteiros(279, Porta(100, 190));

            Assert.NotNull(PosicaoNoTrecho.VaoQueContem(candidato, 3)); // 120–159
            Assert.Null(PosicaoNoTrecho.VaoQueContem(candidato, 2));    // 80–119 cruza o batente
        }

        [Fact]
        public void PlantaModular_PortaA12cmDoT_ChegaAoSegmentoA4cmDaPonta()
        {
            // A parede 1136438 nasce no T da 1136437: o segmento começa na face (7) + junta (1) = 8; o batente está em 12.
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            var eixos = PlantasComAberturas.Modular();
            var paredes = eixos.ToDictionary(eixo => eixo.Id);
            var grafo = MontadorDeGrafo.Montar(eixos, configuracao.Tolerancias);
            var linhas = MontadorDeLinhas.Montar(grafo, paredes, configuracao.Tolerancias.EspessuraDoNucleoCm);

            var segmentos = linhas
                .SelectMany(linha => MontadorDeSegmentos.Montar(linha, BlocosDe14, paredes,
                                                                no => DecisaoDeQuemPassaPorRegra(no, paredes, configuracao),
                                                                configuracao.Tolerancias, $"Linha {linha.Id}").Segmentos)
                .Select(posicionado => posicionado.Segmento)
                .ToList();

            var (segmento, vao) = segmentos.SelectMany(seg => seg.Vaos.Select(vaoDoSegmento => (seg, vaoDoSegmento)))
                                           .Single(item => item.vaoDoSegmento.AberturaId == "1149855");

            var distanciaAPontaMaisPerto = Math.Min(vao.InicioCm, segmento.ComprimentoCm - vao.FimCm);
            Assert.Equal(4, distanciaAPontaMaisPerto, 6);
            Assert.Equal(91, vao.LarguraCm, 6);
            Assert.Equal(1, segmento.NumeroDaFiada);

            // Todas as 7 aberturas chegam a algum segmento.
            Assert.Equal(7, segmentos.SelectMany(seg => seg.Vaos).Select(vaoDoSegmento => vaoDoSegmento.AberturaId).Distinct().Count());
        }

        private static IReadOnlySet<string> DecisaoDeQuemPassaPorRegra(No no, IReadOnlyDictionary<string, EixoDeParede> paredes, ConfiguracaoPrimeiraFiada configuracao)
            => Core.PrimeiraFiada.Regras.QuemPassa.DecisaoDeQuemPassa.PorRegra(no, paredes, configuracao.QuemPassa);
    }
}
