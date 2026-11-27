using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Geometria;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using JFSForge.Core.PrimeiraFiada.Nos;
using JFSForge.Core.PrimeiraFiada.Regras.Amarracao;
using Xunit.Abstractions;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>Etapa 4: 2ª fiada prevista, amarração entre fiadas e otimização de quem passa.</summary>
    public class PrevisaoTests
    {
        private readonly ITestOutputHelper saida;

        public PrevisaoTests(ITestOutputHelper saida)
        {
            this.saida = saida;
        }

        private static EixoDeParede Parede(string id, double inicioX, double inicioY, double fimX, double fimY, long ordem = 0)
            => new(id, new Vetor2(inicioX, inicioY), new Vetor2(fimX, fimY), 14, ordem);

        private static ConfiguracaoPrimeiraFiada ComModo(ModoDeOtimizacao modo, double? limiar = null)
        {
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            configuracao.Otimizacao.Modo = modo;
            if (limiar.HasValue)
                configuracao.Otimizacao.Limiar = limiar.Value;
            return configuracao;
        }

        private static EixoDeParede[] SalaComParedeInterna() => new[]
        {
            Parede("Sul", 0, 0, 515, 0, ordem: 1),
            Parede("Leste", 515, 0, 515, 400, ordem: 2),
            Parede("Norte", 515, 400, 0, 400, ordem: 3),
            Parede("Oeste", 0, 400, 0, 0, ordem: 4),
            Parede("Meio", 255, 0, 255, 400, ordem: 5),
        };

        [Fact]
        public void SegundaFiadaInverteQuemPassaNoCanto()
        {
            var plano = PlanejadorComPrevisao.Planejar(
                new[] { Parede("A", 0, 0, 300, 0), Parede("B", 0, 0, 0, 200) },
                ComModo(ModoDeOtimizacao.SoRegra));

            var horizontal = plano.LinhaDaParede("A");
            var vertical = plano.LinhaDaParede("B");

            Assert.Equal(TipoDePonta.Canto, horizontal.PrimeiraFiada.Entrada.Segmentos[0].Segmento.PontaInicio);
            Assert.Equal(TipoDePonta.Encontro, horizontal.SegundaFiadaPrevista.Entrada.Segmentos[0].Segmento.PontaInicio);

            Assert.Equal(TipoDePonta.Encontro, vertical.PrimeiraFiada.Entrada.Segmentos[0].Segmento.PontaInicio);
            Assert.Equal(TipoDePonta.Canto, vertical.SegundaFiadaPrevista.Entrada.Segmentos[0].Segmento.PontaInicio);
        }

        [Fact]
        public void ParedeSolta_SegundaFiadaComecaComMeioBlocoParaNaoDarPrumo()
        {
            // 10 × 39 + 9 juntas = 399. Sem a previsão, as duas fiadas seriam iguais: 9 juntas a prumo.
            var plano = PlanejadorComPrevisao.Planejar(new[] { Parede("A", 0, 0, 399, 0) }, ComModo(ModoDeOtimizacao.SoRegra));
            var linha = Assert.Single(plano.Linhas);

            Assert.DoesNotContain(linha.MotivosDeAmarracao, motivo => motivo.Contains("a prumo"));
            Assert.NotEqual(
                linha.PrimeiraFiada.Pecas.Select(peca => peca.Peca.ComprimentoCm),
                linha.SegundaFiadaPrevista.Pecas.Select(peca => peca.Peca.ComprimentoCm));
            // Uma das duas fiadas começa (ou termina) com meio bloco para desencontrar as juntas.
            Assert.Contains(linha.PrimeiraFiada.Pecas.Concat(linha.SegundaFiadaPrevista.Pecas), peca => peca.Peca.ComprimentoCm == 19);
        }

        [Fact]
        public void JuntaAPrumo_ContaJuntasAMenosDe3Cm()
        {
            var blocos = Core.PrimeiraFiada.Linhas.RegistroDeLinhas.PorId("14")!;
            var contexto = new ContextoDeAmarracao(blocos, new[] { 39.5, 79.5 }, new[] { 40.5, 99.5 }, ConfiguracaoPrimeiraFiada.Fabrica());

            Assert.Equal(1, new JuntaAPrumo().Avaliar(contexto).Custo);
            Assert.Equal(0, new AmarracaoFraca().Avaliar(contexto).Custo);
            // 40,5 está a 1 cm de 39,5 (prumo); 99,5 está a 20 cm de 79,5 (meio bloco: ideal, sem custo).
            Assert.Equal(0, new AmarracaoMenorQueMeioBloco().Avaliar(contexto).Custo);
        }

        [Fact]
        public void ModoSoRegra_NaoTestaCombinacoesNemDesvia()
        {
            var plano = PlanejadorComPrevisao.Planejar(SalaComParedeInterna(), ComModo(ModoDeOtimizacao.SoRegra));

            Assert.Equal(1, plano.CombinacoesAvaliadas);
            Assert.Empty(plano.Desvios);
            Assert.Equal(plano.CustoPelaRegra, plano.CustoTotal, 6);
        }

        [Fact]
        public void ModoLivre_NuncaFicaPiorQueARegra()
        {
            var plano = PlanejadorComPrevisao.Planejar(SalaComParedeInterna(), ComModo(ModoDeOtimizacao.Livre));

            Assert.True(plano.CombinacoesAvaliadas > 1);
            Assert.True(plano.CustoTotal <= plano.CustoPelaRegra + 1e-9);
            if (plano.CustoTotal < plano.CustoPelaRegra - 1e-9)
                Assert.NotEmpty(plano.Desvios);
        }

        [Fact]
        public void ModoComLimiar_LimiarAltoSegueARegraELimiarZeroIgualaOLivre()
        {
            var comLimiarAlto = PlanejadorComPrevisao.Planejar(SalaComParedeInterna(), ComModo(ModoDeOtimizacao.ComLimiar, limiar: 1e9));
            Assert.Empty(comLimiarAlto.Desvios);
            Assert.Equal(comLimiarAlto.CustoPelaRegra, comLimiarAlto.CustoTotal, 6);

            var livre = PlanejadorComPrevisao.Planejar(SalaComParedeInterna(), ComModo(ModoDeOtimizacao.Livre));
            var comLimiarZero = PlanejadorComPrevisao.Planejar(SalaComParedeInterna(), ComModo(ModoDeOtimizacao.ComLimiar, limiar: 0));
            Assert.Equal(livre.CustoTotal, comLimiarZero.CustoTotal, 6);
        }

        [Fact]
        public void LimiarDeFabrica_DesviaSoQuandoOGanhoDeCadaEncontroCompensa()
        {
            // Calibração: na sala simples cada canto desviado ganha ~174 pontos (vale); com a parede interna os três
            // desvios juntos ganham só ~18 pontos, e cada um isolado fica abaixo de 100 (não vale).
            var salaSimples = new[]
            {
                Parede("Sul", 0, 0, 515, 0, ordem: 1), Parede("Leste", 515, 0, 515, 400, ordem: 2),
                Parede("Norte", 515, 400, 0, 400, ordem: 3), Parede("Oeste", 0, 400, 0, 0, ordem: 4),
            };
            var planoSimples = PlanejadorComPrevisao.Planejar(salaSimples, ConfiguracaoPrimeiraFiada.Fabrica());
            Assert.Equal(2, planoSimples.Desvios.Count);
            Assert.All(planoSimples.Desvios, desvio => Assert.True(desvio.Ganho > OpcoesDeOtimizacao.FaixaLimiar.Fabrica));

            var planoComInterna = PlanejadorComPrevisao.Planejar(SalaComParedeInterna(), ConfiguracaoPrimeiraFiada.Fabrica());
            Assert.Empty(planoComInterna.Desvios);
        }

        [Fact]
        public void DecisaoFixaPorBlocoExistenteNaoEhOtimizada()
        {
            // O canto de baixo à esquerda já tem blocos em que a vertical (Oeste) passa.
            var paredes = SalaComParedeInterna();
            var plano = PlanejadorComPrevisao.Planejar(paredes, ComModo(ModoDeOtimizacao.Livre), decisoesFixas: no =>
                no.Posicao.DistanciaAte(new Vetor2(0, 0)) < 1 ? new HashSet<string> { "Oeste" } : null);

            var canto = plano.Grafo.Nos.Single(no => no.Posicao.DistanciaAte(new Vetor2(0, 0)) < 1);
            Assert.Equal(new[] { "Oeste" }, plano.QuemPassa[canto.Id]);
            Assert.DoesNotContain(plano.Desvios, desvio => desvio.No.Id == canto.Id);
        }

        [Fact]
        public void SoAsLinhasDasParedesProcessadasSaoPlanejadas()
        {
            var plano = PlanejadorComPrevisao.Planejar(SalaComParedeInterna(), ComModo(ModoDeOtimizacao.SoRegra),
                paredesProcessadas: new HashSet<string> { "Meio" });

            var linha = Assert.Single(plano.Linhas);
            Assert.Contains("Meio", linha.Linha.Paredes);
        }

        [Fact]
        public void Tempo_PlantaComCantosTsECruz()
        {
            // Planta de referência para medir o desempenho: perímetro, uma parede interna em cada direção (T nas pontas, cruz no meio).
            var paredes = new[]
            {
                Parede("Sul", 0, 0, 815, 0, 1), Parede("Leste", 815, 0, 815, 600, 2),
                Parede("Norte", 815, 600, 0, 600, 3), Parede("Oeste", 0, 600, 0, 0, 4),
                Parede("InternaVertical", 415, 0, 415, 600, 5), Parede("InternaHorizontal", 0, 300, 815, 300, 6),
            };

            var plano = PlanejadorComPrevisao.Planejar(paredes, ConfiguracaoPrimeiraFiada.Fabrica());

            saida.WriteLine($"Paredes: {paredes.Length} | linhas: {plano.Linhas.Count} | combinações: {plano.CombinacoesAvaliadas} | " +
                            $"tempo: {plano.Tempo.TotalMilliseconds:0} ms | desvios: {plano.Desvios.Count}");
            foreach (var aviso in plano.Avisos)
                saida.WriteLine("  " + aviso);

            Assert.True(plano.Linhas.All(linha => linha.PrimeiraFiada.Completa));
            Assert.True(plano.Tempo < TimeSpan.FromSeconds(30), $"Planejamento levou {plano.Tempo.TotalSeconds:0.0} s");
        }
    }
}
