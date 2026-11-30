using JFSForge.Core.PrimeiraFiada.Regras.QuemPassa;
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
            var blocos = Core.PrimeiraFiada.Linhas.RegistroDeLinhas.PorId(Core.PrimeiraFiada.Linhas.Linha14x39.Id)!;
            var contexto = new ContextoDeAmarracao(blocos, new[] { 39.5, 79.5 }, new[] { 40.5, 99.5 }, ConfiguracaoPrimeiraFiada.Fabrica());

            Assert.Equal(1 * blocos.Pesos.JuntaAPrumo, new JuntaAPrumo().Avaliar(contexto).Custo); // uma junta a prumo
            Assert.Equal(0, new AmarracaoFraca().Avaliar(contexto).Custo);
            // 40,5 está a 1 cm de 39,5 (prumo); 99,5 está a 20 cm de 79,5 (meio bloco: ideal, sem custo).
            Assert.Equal(0, new AmarracaoMenorQueMeioBloco().Avaliar(contexto).Custo);
        }

        [Fact]
        public void ModoSoRegra_SoTestaOsTENaoDesviaNoLNemNaCruz()
        {
            // A sala com parede interna tem dois T: no modo só regra, testa só as 4 combinações deles (encaixe).
            var plano = PlanejadorComPrevisao.Planejar(SalaComParedeInterna(), ComModo(ModoDeOtimizacao.SoRegra));

            Assert.Equal(4, plano.CombinacoesAvaliadas);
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
        public void LimiarDeFabrica_DesviosDeLECruzCompensamETNuncaEhDesvio()
        {
            // Os números exatos mudam a cada ajuste da tabela de peças; o que não pode mudar: cada desvio ganha mais que o
            // limiar, o conjunto ganha da regra por mais que o limiar, e o T nunca aparece como desvio.
            var salaSimples = new[]
            {
                Parede("Sul", 0, 0, 515, 0, ordem: 1), Parede("Leste", 515, 0, 515, 400, ordem: 2),
                Parede("Norte", 515, 400, 0, 400, ordem: 3), Parede("Oeste", 0, 400, 0, 0, ordem: 4),
            };

            foreach (var paredes in new[] { salaSimples, SalaComParedeInterna(), PlantaDoPrimeiroTesteNoRevit(115) })
            {
                var plano = PlanejadorComPrevisao.Planejar(paredes, ConfiguracaoPrimeiraFiada.Fabrica());
                Assert.All(plano.Desvios, desvio => Assert.True(desvio.Ganho > OpcoesDeOtimizacao.FaixaLimiar.Fabrica));
                Assert.All(plano.Desvios, desvio => Assert.False(DecisaoDeQuemPassa.DecidePeloEncaixe(desvio.No)));
                if (plano.Desvios.Count > 0)
                    Assert.True(plano.CustoPelaRegra - plano.CustoTotal > OpcoesDeOtimizacao.FaixaLimiar.Fabrica);
            }
        }

        /// <summary>Planta do primeiro teste no Revit (relativa ao canto de baixo à esquerda); a parede 7 cruza o topo.</summary>
        private static EixoDeParede[] PlantaDoPrimeiroTesteNoRevit(double posicaoDaParedeQueCruza) => new[]
        {
            Parede("1", 0, 240, 440, 240, ordem: 1), Parede("2", 440, 240, 440, 0, ordem: 2),
            Parede("3", 440, 0, 0, 0, ordem: 3), Parede("4", 0, 0, 0, 240, ordem: 4),
            Parede("5", 220, 240, 220, 150, ordem: 5), Parede("6", 220, 150, 440, 150, ordem: 6),
            Parede("7", posicaoDaParedeQueCruza, 0, posicaoDaParedeQueCruza, 340, ordem: 7),
            Parede("8", posicaoDaParedeQueCruza, 340, posicaoDaParedeQueCruza + 170, 340, ordem: 8),
        };

        [Fact]
        public void PlantaDoRevit_ParedesNoModuloFechamAsDuasFiadas()
        {
            // Inclui a parede 5 (90 cm entre um T e um L): na 2ª fiada precisa de 34 + 19 + 9 + 4 + 34,
            // que o limite de peças especiais por segmento bloqueava.
            var plano = PlanejadorComPrevisao.Planejar(PlantaDoPrimeiroTesteNoRevit(115), ConfiguracaoPrimeiraFiada.Fabrica());

            Assert.All(plano.Linhas, linha =>
            {
                Assert.True(linha.PrimeiraFiada.Completa, $"1ª fiada incompleta: {string.Join(", ", linha.Linha.Paredes)}");
                Assert.True(linha.SegundaFiadaPrevista.Completa, $"2ª fiada incompleta: {string.Join(", ", linha.Linha.Paredes)}");
            });
        }

        [Fact]
        public void PlantaDoRevit_ParedeForaDoModuloFechaComJuntasVariaveis()
        {
            // A 113 cm do eixo do canto a peça de T (54 centrada) fica 2 cm fora da grade de 5 cm: nunca deixar sem bloco —
            // a diferença vai para as juntas, e o trecho fica marcado (o Revit pinta a parede de vermelho).
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            var plano = PlanejadorComPrevisao.Planejar(PlantaDoPrimeiroTesteNoRevit(113), configuracao);

            Assert.All(plano.Linhas, linha =>
            {
                Assert.True(linha.PrimeiraFiada.Completa, $"1ª incompleta: {string.Join(", ", linha.Linha.Paredes)}");
                Assert.True(linha.SegundaFiadaPrevista.Completa, $"2ª incompleta: {string.Join(", ", linha.Linha.Paredes)}");
            });

            var linhaDeBaixo = plano.LinhaDaParede("3");
            var trechos = linhaDeBaixo.PrimeiraFiada.JuntasVariaveis;
            Assert.NotEmpty(trechos);
            Assert.All(trechos, trecho => Assert.Contains("3", trecho.Paredes));
            Assert.All(trechos, trecho => Assert.True(configuracao.ForaDoModulo.JuntaNaFaixaIdeal(trecho.JuntaRealCm)));
            Assert.Contains(linhaDeBaixo.PrimeiraFiada.Avisos, aviso => aviso.Contains("fora do módulo"));
        }

        [Fact]
        public void PlantaAleatoriaDoRevit_NuncaDeixaTrechoSemBloco()
        {
            // Planta do segundo teste no Revit: quase todas as medidas fora do módulo.
            var plano = PlanejadorComPrevisao.Planejar(PlantaAleatoriaDoSegundoTesteNoRevit(), ConfiguracaoPrimeiraFiada.Fabrica());

            Assert.Equal(0, SegmentosSemModulacao(plano));
        }

        /// <summary>Planta do segundo teste no Revit (paredes aleatórias, quase todas fora do módulo de 5 cm).</summary>
        private static EixoDeParede[] PlantaAleatoriaDoSegundoTesteNoRevit() => new[]
        {
            Parede("1", 0, 266, 440, 266, ordem: 1), Parede("2", 440, 266, 440, 0, ordem: 2),
            Parede("3", 440, 0, 0, 0, ordem: 3), Parede("4", 0, 0, 0, 266, ordem: 4),
            Parede("5", 256, 266, 256, 176, ordem: 5), Parede("6", 256, 176, 440, 176, ordem: 6),
            Parede("7", 113, 0, 113, 340, ordem: 7), Parede("8", 113, 340, 283, 340, ordem: 8),
        };

        private static int SegmentosSemModulacao(PlanoDaPrimeiraFiada plano)
            => plano.Linhas.Sum(linha => linha.PrimeiraFiada.Resultados.Count(resultado => resultado.Escolhido == null)
                                       + linha.SegundaFiadaPrevista.Resultados.Count(resultado => resultado.Escolhido == null));

        [Fact]
        public void Otimizacao_NaoDesviaParaQuebrarAModulacao()
        {
            // No teste no Revit um T desviou (o pé passou na 1ª fiada) porque trecho sem modulação custava zero.
            var paredes = PlantaAleatoriaDoSegundoTesteNoRevit();
            var pelaRegra = PlanejadorComPrevisao.Planejar(paredes, ComModo(ModoDeOtimizacao.SoRegra));
            var comLimiar = PlanejadorComPrevisao.Planejar(paredes, ConfiguracaoPrimeiraFiada.Fabrica());
            var livre = PlanejadorComPrevisao.Planejar(paredes, ComModo(ModoDeOtimizacao.Livre));

            saida.WriteLine($"Segmentos sem modulação — regra: {SegmentosSemModulacao(pelaRegra)} | com limiar: {SegmentosSemModulacao(comLimiar)} | livre: {SegmentosSemModulacao(livre)}");
            foreach (var desvio in comLimiar.Desvios)
                saida.WriteLine("  " + desvio);

            Assert.True(SegmentosSemModulacao(comLimiar) <= SegmentosSemModulacao(pelaRegra));
            Assert.True(SegmentosSemModulacao(livre) <= SegmentosSemModulacao(pelaRegra));
        }

        [Fact]
        public void ModoComLimiar_NuncaFicaPiorQueARegra()
        {
            foreach (var paredes in new[] { SalaComParedeInterna(), PlantaDoPrimeiroTesteNoRevit(115) })
            {
                var plano = PlanejadorComPrevisao.Planejar(paredes, ConfiguracaoPrimeiraFiada.Fabrica());
                Assert.True(plano.CustoTotal <= plano.CustoPelaRegra + 1e-9);
                if (plano.Desvios.Count > 0)
                    Assert.True(plano.CustoPelaRegra - plano.CustoTotal > OpcoesDeOtimizacao.FaixaLimiar.Fabrica);
            }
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
