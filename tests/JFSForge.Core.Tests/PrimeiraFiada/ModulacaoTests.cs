using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using JFSForge.Core.PrimeiraFiada.Nos;
using JFSForge.Core.PrimeiraFiada.Regras;
using JFSForge.Core.PrimeiraFiada.Regras.Preferencias;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    public class ModulacaoTests
    {
        private static readonly LinhaDeBlocos BlocosDe14 = RegistroDeLinhas.PorId(Linha14x39.Id)!;
        private static readonly LinhaDeBlocos BlocosDe19 = RegistroDeLinhas.PorId(Linha19x39.Id)!;

        private static ResultadoDaModulacao Modular(LinhaDeBlocos linha, double comprimento, TipoDePonta pontaDoInicio, TipoDePonta pontaDoFim,
                                                    ConfiguracaoPrimeiraFiada? configuracao = null)
            => AvaliadorDeModulacao.Modular(
                new SegmentoDeModulacao(linha, comprimento, pontaDoInicio, pontaDoFim, "teste"),
                configuracao ?? ConfiguracaoPrimeiraFiada.Fabrica());

        private static int[] ComprimentosEscolhidos(ResultadoDaModulacao resultado)
            => resultado.Escolhido!.Candidato.Pecas.Select(peca => peca.ComprimentoCm).ToArray();

        [Fact]
        public void PecaDesligada_NuncaApareceEntreOsNos()
        {
            // 299 fecha normalmente com 34 e/ou 4; desligados (D22), a linha precisa fechar sem eles.
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            var pecas = configuracao.Linhas[Linha14x39.Id].Pecas;
            pecas[34] = pecas[34] with { UsarEntreOsNos = false };
            pecas[4] = pecas[4] with { UsarEntreOsNos = false };
            var linha = configuracao.LinhaPorEspessura(14)!;

            foreach (var (inicio, fim) in new[] { (TipoDePonta.Encontro, TipoDePonta.Encontro), (TipoDePonta.Canto, TipoDePonta.Canto), (TipoDePonta.Livre, TipoDePonta.Encontro) })
            {
                var resultado = Modular(linha, 299, inicio, fim, configuracao);
                Assert.NotNull(resultado.Escolhido);
                Assert.DoesNotContain(34, ComprimentosEscolhidos(resultado));
                Assert.DoesNotContain(4, ComprimentosEscolhidos(resultado));
            }
        }

        [Fact]
        public void CompensadoresDesligados_JuntasAbsorvemASobra()
        {
            // Sem 4 e 9, a sobra pequena vai para as juntas em vez de virar compensador.
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            var pecas = configuracao.Linhas[Linha14x39.Id].Pecas;
            pecas[4] = pecas[4] with { UsarEntreOsNos = false };
            pecas[9] = pecas[9] with { UsarEntreOsNos = false };
            var linha = configuracao.LinhaPorEspessura(14)!;

            var resultado = Modular(linha, 284, TipoDePonta.Encontro, TipoDePonta.Encontro, configuracao);

            Assert.NotNull(resultado.Escolhido);
            Assert.DoesNotContain(4, ComprimentosEscolhidos(resultado));
            Assert.DoesNotContain(9, ComprimentosEscolhidos(resultado));
        }

        [Fact]
        public void SoInteiros_QuandoFechaNoModulo()
        {
            // 7 × 39 + 6 juntas = 279
            var resultado = Modular(BlocosDe14, 279, TipoDePonta.Encontro, TipoDePonta.Encontro);

            Assert.Equal(Enumerable.Repeat(39, 7), ComprimentosEscolhidos(resultado));
            Assert.Equal(0, resultado.Escolhido!.Candidato.FolgaTotalCm);
        }

        [Fact]
        public void CantoNoInicio_EncontroNoFim()
        {
            // 34 + 7 × 39 + 7 juntas = 314 (exemplo do D15: passa num canto, para no outro)
            var resultado = Modular(BlocosDe14, 314, TipoDePonta.Canto, TipoDePonta.Encontro);

            Assert.Equal(new[] { 34 }.Concat(Enumerable.Repeat(39, 7)), ComprimentosEscolhidos(resultado));
        }

        [Fact]
        public void CantoNasDuasPontas_QuinaComPecaPermitidaESem19NoTrecho()
        {
            // Passa nos dois cantos. O 19 no trecho é a última opção (tabela da linha 14): fecha com 34/39 nas quinas.
            var resultado = Modular(BlocosDe14, 329, TipoDePonta.Canto, TipoDePonta.Canto);
            var comprimentos = ComprimentosEscolhidos(resultado);

            Assert.Contains(comprimentos[0], new[] { 34, 39, 54 });
            Assert.Contains(comprimentos[^1], new[] { 34, 39, 54 });
            Assert.DoesNotContain(19, comprimentos);
        }

        [Fact]
        public void SobraDeMeioBloco_FechaSem19()
        {
            // 299 = 7 × 39 + 19 + 7 juntas, mas o 19 no trecho é a última opção: fecha com 34 e/ou 4.
            var comprimentos = ComprimentosEscolhidos(Modular(BlocosDe14, 299, TipoDePonta.Encontro, TipoDePonta.Encontro));

            Assert.DoesNotContain(19, comprimentos);
            Assert.DoesNotContain(9, comprimentos);
        }

        [Theory]
        [InlineData(289)]
        [InlineData(299)]
        [InlineData(304)]
        [InlineData(309)]
        public void CompensadoresNuncaVizinhos(double comprimento)
        {
            foreach (var (pontaDoInicio, pontaDoFim) in new[] { (TipoDePonta.Encontro, TipoDePonta.Encontro), (TipoDePonta.Canto, TipoDePonta.Encontro), (TipoDePonta.Canto, TipoDePonta.Canto) })
            {
                var resultado = Modular(BlocosDe14, comprimento, pontaDoInicio, pontaDoFim);
                if (resultado.Escolhido == null)
                    continue;

                var pecas = resultado.Escolhido.Candidato.Pecas;
                for (var indice = 1; indice < pecas.Count; indice++)
                    Assert.False(pecas[indice].Cumpre(PapelPeca.Compensador) && pecas[indice - 1].Cumpre(PapelPeca.Compensador),
                        $"{comprimento} cm ({pontaDoInicio}→{pontaDoFim}): {resultado.Escolhido.Candidato.Resumo()}");
            }
        }

        [Theory]
        [InlineData(84)]   // 39 + 39 + 4
        [InlineData(129)]  // 3 × 39 + 9 (ou equivalente)
        [InlineData(164)]
        public void CompensadorLongeDo54FixoDoTEDaCruz(double comprimento)
        {
            // Trecho entre um encontro e o 54 fixo de um T/cruz: o compensador vai para o lado do encontro.
            var resultado = Modular(BlocosDe14, comprimento, TipoDePonta.Encontro, TipoDePonta.PecaFixa);
            var pecas = resultado.Escolhido!.Candidato.Pecas;

            Assert.False(pecas[^1].Cumpre(PapelPeca.Compensador), resultado.Escolhido.Candidato.Resumo());
            Assert.DoesNotContain(resultado.Escolhido.Parcelas, parcela => parcela.RegraId == "peca-ao-lado-do-54");
        }

        [Fact]
        public void PontaLivre_19NaPontaSemCusto()
        {
            // 299 com uma ponta livre: o 19 é a peça normal da ponta livre (custo zero na tabela).
            var resultado = Modular(BlocosDe14, 299, TipoDePonta.Encontro, TipoDePonta.Livre);
            var comprimentos = ComprimentosEscolhidos(resultado);

            Assert.Equal(19, comprimentos[^1]);
            Assert.Empty(resultado.Avisos);
        }

        [Fact]
        public void Unico19PossivelNoTrecho_GeraAviso()
        {
            // Linha só com 39 e 19: 59 cm entre dois encontros só fecha com 39 + 19 — o 19 no trecho vira aviso.
            var linha = new LinhaDeBlocos("teste", "Teste", 14, 40, 1,
                new[] { new PecaDaLinha(39, "A", PapelPeca.Inteiro), new PecaDaLinha(19, "B", PapelPeca.Meio) })
            {
                CustoDasPecas = new TabelaDeCustoDasPecas(new Dictionary<int, CustoDaPeca>
                {
                    [39] = new CustoDaPeca { NoTrecho = 0, NaQuina = 0, NaPontaLivre = 0 },
                    [19] = new CustoDaPeca { NoTrecho = 300, NaQuina = null, NaPontaLivre = 0, AvisarNoTrecho = true },
                }),
            };
            var segmento = new SegmentoDeModulacao(linha, 59, TipoDePonta.Encontro, TipoDePonta.Encontro, "teste");
            var resultado = AvaliadorDeModulacao.Modular(segmento, ConfiguracaoPrimeiraFiada.Fabrica());

            Assert.Contains(19, resultado.Escolhido!.Candidato.Pecas.Select(peca => peca.ComprimentoCm));
            Assert.NotEmpty(CustoDasPecasNoTrecho.Avisos(resultado.Escolhido.Candidato));
        }

        [Fact]
        public void CompensadorUnicoVaiParaOMeioDaParede()
        {
            // 7 × 39 + 4 + 7 juntas = 284. O 4 nunca na ponta livre e é empurrado para o meio do trecho.
            var resultado = Modular(BlocosDe14, 284, TipoDePonta.Livre, TipoDePonta.Encontro);
            var candidato = resultado.Escolhido!.Candidato;
            var comprimentos = ComprimentosEscolhidos(resultado);

            Assert.Single(comprimentos, 4);
            Assert.True(candidato.EstaNoMiolo(Array.IndexOf(comprimentos, 4)), candidato.Resumo());
        }

        [Fact]
        public void CompensadorNuncaNaPontaLivre()
        {
            // Trecho curto entre ponta livre e encontro: mesmo sem miolo, o 4/9 não pode ficar na ponta livre.
            foreach (var comprimento in new double[] { 44, 49, 84, 89 })
            {
                var resultado = Modular(BlocosDe14, comprimento, TipoDePonta.Encontro, TipoDePonta.Livre);
                if (resultado.Escolhido == null)
                    continue;

                Assert.False(resultado.Escolhido.Candidato.Pecas[^1].Cumpre(PapelPeca.Compensador), $"{comprimento}: {resultado.Escolhido.Candidato.Resumo()}");
            }
        }

        [Fact]
        public void NoveNuncaEncostadoNo54DoTOuDaCruz()
        {
            // Pé do T / parede que para na cruz: a ponta encosta no 54. 89 = 39 + 39 + 9 (+2 juntas): o 9 não pode ficar ali.
            var linha = Core.PrimeiraFiada.Linhas.RegistroDeLinhas.PorId(Core.PrimeiraFiada.Linhas.Linha14x39.Id)!;
            foreach (var tipoDoNo in new[] { TipoDeNo.T, TipoDeNo.Cruz })
            {
                var segmento = new SegmentoDeModulacao(linha, 89, TipoDePonta.Encontro, TipoDePonta.Encontro, "teste",
                                                       noDoInicio: tipoDoNo, noDoFim: tipoDoNo);
                var resultado = AvaliadorDeModulacao.Modular(segmento, ConfiguracaoPrimeiraFiada.Fabrica());
                if (resultado.Escolhido == null)
                    continue;

                var pecas = resultado.Escolhido.Candidato.Pecas;
                Assert.NotEqual(9, pecas[0].ComprimentoCm);
                Assert.NotEqual(9, pecas[^1].ComprimentoCm);
            }
        }

        [Fact]
        public void NoveEncostadoNaQuinaEhRarissimo_QuatroEhPermitido()
        {
            var linha = Core.PrimeiraFiada.Linhas.RegistroDeLinhas.PorId(Core.PrimeiraFiada.Linhas.Linha14x39.Id)!;
            PecaDaLinha Peca(int comprimento) => linha.PorComprimento(comprimento)!;
            var regra = new Core.PrimeiraFiada.Regras.Preferencias.PecaEncostadaNaQuina();
            var contexto = new ContextoDeAvaliacao(null!, ConfiguracaoPrimeiraFiada.Fabrica());

            // Parede que passa no canto: a peça logo depois da quina.
            var passaNoCanto = new SegmentoDeModulacao(linha, 200, TipoDePonta.Canto, TipoDePonta.Encontro, "teste", TipoDeNo.L, TipoDeNo.L);
            Assert.Equal(250, regra.Avaliar(new Candidato(passaNoCanto, new[] { Peca(34), Peca(9), Peca(39) }), contexto).Custo);
            Assert.Equal(0, regra.Avaliar(new Candidato(passaNoCanto, new[] { Peca(34), Peca(4), Peca(39) }), contexto).Custo);

            // Parede que para no L: a primeira peça, perpendicular à quina da outra.
            var paraNoL = new SegmentoDeModulacao(linha, 200, TipoDePonta.Encontro, TipoDePonta.Encontro, "teste", TipoDeNo.L, TipoDeNo.T);
            Assert.Equal(250, regra.Avaliar(new Candidato(paraNoL, new[] { Peca(9), Peca(39), Peca(39) }), contexto).Custo);
            Assert.Equal(0, regra.Avaliar(new Candidato(paraNoL, new[] { Peca(4), Peca(39), Peca(39) }), contexto).Custo);
        }

        [Fact]
        public void QuatroPodeFicarNaAmarracaoDoL()
        {
            // Ponta que para num L: o 4 encostado perpendicular ao bloco que entra no nó não é empurrado para o meio.
            var linha = Core.PrimeiraFiada.Linhas.RegistroDeLinhas.PorId(Core.PrimeiraFiada.Linhas.Linha14x39.Id)!;
            var segmento = new SegmentoDeModulacao(linha, 44, TipoDePonta.Encontro, TipoDePonta.Encontro, "teste",
                                                   noDoInicio: TipoDeNo.L, noDoFim: TipoDeNo.L);
            var resultado = AvaliadorDeModulacao.Modular(segmento, ConfiguracaoPrimeiraFiada.Fabrica());

            Assert.Equal(new[] { 4, 39 }, resultado.Escolhido!.Candidato.Pecas.Select(peca => peca.ComprimentoCm).OrderBy(comprimento => comprimento));
            Assert.DoesNotContain(resultado.Escolhido.Parcelas, parcela => parcela.RegraId == "peca-fora-do-meio-da-parede");
        }

        [Fact]
        public void TrechoReto_NaoUsaPecaDeCantoNemDeTComoEnchimento()
        {
            // Sem a regra 15, o 54 entrava no lugar do compensador.
            var comprimentos = ComprimentosEscolhidos(Modular(BlocosDe14, 284, TipoDePonta.Encontro, TipoDePonta.Encontro));

            Assert.DoesNotContain(54, comprimentos);
            Assert.DoesNotContain(34, comprimentos);
        }

        [Fact]
        public void ForaDoModulo_OpcaoFolgaNaPontaLivre()
        {
            // Opção não padrão. 2 × 39 + 1 junta = 79; sobram 2 cm (nenhuma combinação fecha 81 exatamente).
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            configuracao.ForaDoModulo.Comportamento = ComportamentoForaDoModulo.FolgaNaPontaLivre;
            var resultado = Modular(BlocosDe14, 81, TipoDePonta.Livre, TipoDePonta.Encontro, configuracao);
            var candidato = resultado.Escolhido!.Candidato;

            Assert.Equal(new[] { 39, 39 }, ComprimentosEscolhidos(resultado));
            Assert.Equal(2, candidato.FolgaInicioCm, 6);
            Assert.Equal(0, candidato.FolgaFimCm, 6);
            Assert.Contains(resultado.Escolhido.Parcelas, parcela => parcela.RegraId == "folga-minima");
        }

        [Fact]
        public void ForaDoModulo_PadraoFechaNasJuntasNuncaDeixaSemBloco()
        {
            // 81 entre dois encontros: 39 + 39 = 79 com 1 junta; os 2 cm vão para as 3 juntas (a do meio e as das pontas).
            var resultado = Modular(BlocosDe14, 81, TipoDePonta.Encontro, TipoDePonta.Encontro);
            var candidato = resultado.Escolhido!.Candidato;

            Assert.Equal(new[] { 39, 39 }, ComprimentosEscolhidos(resultado));
            Assert.Equal(3, candidato.QuantidadeDeJuntasVariaveis);
            Assert.Equal(1 + 2.0 / 3, candidato.JuntaRealCm, 6);
            Assert.Equal(81, candidato.ComprimentoOcupadoCm, 6);
        }

        [Theory]
        [InlineData(82)]   // 2 cm a mais que 80 → juntas maiores
        [InlineData(78)]   // 2 cm a menos que 80 → juntas menores
        [InlineData(253)]
        [InlineData(257)]
        public void ForaDoModulo_JuntasParaMaisOuParaMenosNaFaixaIdeal(double comprimento)
        {
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            var resultado = Modular(BlocosDe14, comprimento, TipoDePonta.Encontro, TipoDePonta.Encontro, configuracao);
            var candidato = resultado.Escolhido!.Candidato;

            Assert.True(candidato.TemJuntasVariaveis);
            Assert.True(configuracao.ForaDoModulo.JuntaNaFaixaIdeal(candidato.JuntaRealCm), $"{comprimento}: junta {candidato.JuntaRealCm:0.##}");
            Assert.Equal(comprimento, candidato.ComprimentoOcupadoCm, 6);
        }

        [Theory]
        [InlineData(280)]
        [InlineData(320)]
        public void NoModulo_NuncaUsaJuntasVariaveis(double comprimento)
        {
            // Medida que fecha com peças: as juntas variáveis nunca substituem um 4 ou um 9.
            var resultado = Modular(BlocosDe14, comprimento - 1, TipoDePonta.Encontro, TipoDePonta.Encontro);
            Assert.False(resultado.Escolhido!.Candidato.TemJuntasVariaveis, resultado.Escolhido.Candidato.Resumo());
        }

        [Fact]
        public void ForaDoModulo_NaoLancar()
        {
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            configuracao.ForaDoModulo.Comportamento = ComportamentoForaDoModulo.NaoLancar;

            var resultado = Modular(BlocosDe14, 81, TipoDePonta.Livre, TipoDePonta.Encontro, configuracao);

            Assert.Null(resultado.Escolhido);
            Assert.Single(resultado.Avisos);
        }

        [Fact]
        public void ForaDoModulo_DistribuirNasJuntas()
        {
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            configuracao.ForaDoModulo.Comportamento = ComportamentoForaDoModulo.DistribuirNasJuntas;

            // 7 × 39 + 6 juntas = 279; sobra 1 cm em 8 juntas (6 entre peças + as 2 das pontas encostadas nos encontros).
            var resultado = Modular(BlocosDe14, 280, TipoDePonta.Encontro, TipoDePonta.Encontro, configuracao);
            var candidato = resultado.Escolhido!.Candidato;

            Assert.Equal(Enumerable.Repeat(39, 7), ComprimentosEscolhidos(resultado));
            Assert.Equal(1.0 / 8, candidato.AcrescimoPorJuntaCm, 6);
            Assert.Equal(8, candidato.QuantidadeDeJuntasVariaveis); // as 6 entre peças e as 2 das pontas
            Assert.Equal(280, candidato.ComprimentoOcupadoCm, 6);
            Assert.Equal(1.0 / 8, candidato.Posicionadas()[0].InicioCm, 6); // a primeira peça começa depois da junta alargada
        }

        [Fact]
        public void Linha19_UsaOInteiroComoPecaDeCanto()
        {
            var resultado = Modular(BlocosDe19, 279, TipoDePonta.Canto, TipoDePonta.Encontro);

            Assert.Equal(Enumerable.Repeat(39, 7), ComprimentosEscolhidos(resultado));
        }

        [Fact]
        public void RestricaoDeCanto_EliminaQuandoNaoCabeAPecaDeCanto()
        {
            var resultado = Modular(BlocosDe14, 19, TipoDePonta.Canto, TipoDePonta.Encontro);

            Assert.Null(resultado.Escolhido);
            Assert.True(resultado.EliminacoesPorRegra.ContainsKey("peca-permitida-no-lugar"));
        }

        [Fact]
        public void RegraDesligadaNaConfiguracaoNaoSeAplica()
        {
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            configuracao.Regras["peca-permitida-no-lugar"] = new AjusteDeRegra { Ligada = false };

            var resultado = Modular(BlocosDe14, 19, TipoDePonta.Canto, TipoDePonta.Encontro, configuracao);

            Assert.Equal(new[] { 19 }, ComprimentosEscolhidos(resultado));
        }

        [Fact]
        public void PesoDaConfiguracaoMultiplicaOPesoDeFabrica()
        {
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            configuracao.Regras["menos-pecas"] = new AjusteDeRegra { Peso = 3 };

            var resultado = Modular(BlocosDe14, 284, TipoDePonta.Livre, TipoDePonta.Encontro, configuracao);
            var parcela = resultado.Escolhido!.Parcelas.Single(item => item.RegraId == "menos-pecas");

            var quantidadeDePecas = resultado.Escolhido.Candidato.Quantidade;
            Assert.Equal(quantidadeDePecas * new MenosPecas().PesoDeFabrica * 3, parcela.Custo, 6);
        }

        [Fact]
        public void SegmentoVazio()
        {
            var resultado = Modular(BlocosDe14, 0, TipoDePonta.Encontro, TipoDePonta.Encontro);

            Assert.NotNull(resultado.Escolhido);
            Assert.Empty(resultado.Escolhido!.Candidato.Pecas);
            Assert.Empty(resultado.Avisos);
        }

        [Fact]
        public void ResultadoEhDeterministico()
        {
            var primeiraExecucao = Modular(BlocosDe14, 329, TipoDePonta.Canto, TipoDePonta.Canto).Escolhido!.Candidato.Resumo();
            var segundaExecucao = Modular(BlocosDe14, 329, TipoDePonta.Canto, TipoDePonta.Canto).Escolhido!.Candidato.Resumo();

            Assert.Equal(primeiraExecucao, segundaExecucao);
        }

        [Fact]
        public void PosicoesDasPecasRespeitamAJunta()
        {
            var resultado = Modular(BlocosDe14, 314, TipoDePonta.Canto, TipoDePonta.Encontro);
            var posicionadas = resultado.Escolhido!.Candidato.Posicionadas();

            Assert.Equal(0, posicionadas[0].InicioCm, 6);
            for (var indice = 1; indice < posicionadas.Count; indice++)
                Assert.Equal(posicionadas[indice - 1].FimCm + 1, posicionadas[indice].InicioCm, 6);
            Assert.Equal(314, posicionadas[^1].FimCm, 6);
        }

        [Fact]
        public void Registro_IdsUnicosENaoVazios()
        {
            var ids = RegistroDeRegras.Todas().Select(regra => regra.Id).ToList();

            Assert.All(ids, id => Assert.False(string.IsNullOrWhiteSpace(id)));
            Assert.Equal(ids.Count, ids.Distinct().Count());
        }

        [Fact]
        public void Registro_LinhaPodeDesligarRegraGeral()
        {
            var linhaDeTeste = new LinhaDeBlocos("T", "Teste", 14, 40, 1,
                new[] { new PecaDaLinha(39, "X", PapelPeca.Inteiro) },
                regrasProprias: Array.Empty<IRegraDeModulacao>(),
                regrasGeraisDesligadas: new[] { "compensadores-separados" });

            var ids = RegistroDeRegras.DaLinha(linhaDeTeste).Select(regra => regra.Id).ToList();

            Assert.DoesNotContain("compensadores-separados", ids);
            Assert.Contains(new MenosPecas().Id, ids);
        }
    }
}
