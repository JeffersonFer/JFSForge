using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using JFSForge.Core.PrimeiraFiada.Regras;
using JFSForge.Core.PrimeiraFiada.Regras.Gerais;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    public class ModulacaoTests
    {
        private static readonly LinhaDeBlocos BlocosDe14 = RegistroDeLinhas.PorId(Linha14.Id)!;
        private static readonly LinhaDeBlocos BlocosDe19 = RegistroDeLinhas.PorId(Linha19.Id)!;

        private static ResultadoDaModulacao Modular(LinhaDeBlocos linha, double comprimento, TipoDePonta pontaDoInicio, TipoDePonta pontaDoFim,
                                                    ConfiguracaoPrimeiraFiada? configuracao = null)
            => AvaliadorDeModulacao.Modular(
                new SegmentoDeModulacao(linha, comprimento, pontaDoInicio, pontaDoFim, "teste"),
                configuracao ?? ConfiguracaoPrimeiraFiada.Fabrica());

        private static int[] ComprimentosEscolhidos(ResultadoDaModulacao resultado)
            => resultado.Escolhido!.Candidato.Pecas.Select(peca => peca.ComprimentoCm).ToArray();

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
        public void CantoNasDuasPontas_MeioBlocoNumaPontaENaoNoMiolo()
        {
            // 34 + 34 + 19 + 6 × 39 + 8 juntas = 329 (exemplo do D15: passa nos dois cantos)
            var resultado = Modular(BlocosDe14, 329, TipoDePonta.Canto, TipoDePonta.Canto);
            var candidato = resultado.Escolhido!.Candidato;
            var comprimentos = ComprimentosEscolhidos(resultado);

            Assert.Equal(34, comprimentos[0]);
            Assert.Equal(34, comprimentos[^1]);
            Assert.Single(comprimentos, 19);
            Assert.DoesNotContain(comprimentos, comprimento => comprimento < 14);

            var posicaoDoMeioBloco = Array.IndexOf(comprimentos, 19);
            Assert.False(candidato.EstaNoMiolo(posicaoDoMeioBloco));
        }

        [Fact]
        public void MeioBlocoVaiParaUmaPonta()
        {
            // 7 × 39 + 19 + 7 juntas = 299
            var comprimentos = ComprimentosEscolhidos(Modular(BlocosDe14, 299, TipoDePonta.Encontro, TipoDePonta.Encontro));

            Assert.Single(comprimentos, 19);
            Assert.True(comprimentos[0] == 19 || comprimentos[^1] == 19);
        }

        [Fact]
        public void CompensadorUnicoNaPonta()
        {
            // 7 × 39 + 4 + 7 juntas = 284
            var resultado = Modular(BlocosDe14, 284, TipoDePonta.Livre, TipoDePonta.Encontro);
            var comprimentos = ComprimentosEscolhidos(resultado);

            Assert.Single(comprimentos, 4);
            Assert.True(comprimentos[0] == 4 || comprimentos[^1] == 4);
            Assert.Contains(resultado.Escolhido!.Parcelas, parcela => parcela.RegraId == "menos-compensadores");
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
        public void ForaDoModulo_FolgaFicaNaPontaLivre()
        {
            // 2 × 39 + 1 junta = 79; sobram 2 cm (nenhuma combinação fecha 81 exatamente).
            var resultado = Modular(BlocosDe14, 81, TipoDePonta.Livre, TipoDePonta.Encontro);
            var candidato = resultado.Escolhido!.Candidato;

            Assert.Equal(new[] { 39, 39 }, ComprimentosEscolhidos(resultado));
            Assert.Equal(2, candidato.FolgaInicioCm, 6);
            Assert.Equal(0, candidato.FolgaFimCm, 6);
            Assert.Contains(resultado.Escolhido.Parcelas, parcela => parcela.RegraId == "folga-minima");
        }

        [Fact]
        public void ForaDoModulo_SemPontaLivreNaoFechaEAvisa()
        {
            var resultado = Modular(BlocosDe14, 81, TipoDePonta.Encontro, TipoDePonta.Encontro);

            Assert.Null(resultado.Escolhido);
            Assert.Contains(resultado.Avisos, aviso => aviso.Contains("sem modulação"));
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

            // 7 × 39 + 6 juntas = 279; sobra 1 cm em 6 juntas.
            var resultado = Modular(BlocosDe14, 280, TipoDePonta.Encontro, TipoDePonta.Encontro, configuracao);
            var candidato = resultado.Escolhido!.Candidato;

            Assert.Equal(Enumerable.Repeat(39, 7), ComprimentosEscolhidos(resultado));
            Assert.Equal(1.0 / 6, candidato.AcrescimoPorJuntaCm, 6);
            Assert.Equal(280, candidato.ComprimentoOcupadoCm, 6);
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
            Assert.True(resultado.EliminacoesPorRegra.ContainsKey("canto-na-ponta-que-passa"));
        }

        [Fact]
        public void RegraDesligadaNaConfiguracaoNaoSeAplica()
        {
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            configuracao.Regras["canto-na-ponta-que-passa"] = new AjusteDeRegra { Ligada = false };

            var resultado = Modular(BlocosDe14, 19, TipoDePonta.Canto, TipoDePonta.Encontro, configuracao);

            Assert.Equal(new[] { 19 }, ComprimentosEscolhidos(resultado));
        }

        [Fact]
        public void PesoDaConfiguracaoMultiplicaOPesoDeFabrica()
        {
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            configuracao.Regras["menos-compensadores"] = new AjusteDeRegra { Peso = 3 };

            var resultado = Modular(BlocosDe14, 284, TipoDePonta.Livre, TipoDePonta.Encontro, configuracao);
            var parcela = resultado.Escolhido!.Parcelas.Single(item => item.RegraId == "menos-compensadores");

            var umCompensador = 1;
            Assert.Equal(umCompensador * new MenosCompensadores().PesoDeFabrica * 3, parcela.Custo, 6);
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
            var linhaDeTeste = new LinhaDeBlocos("T", "Teste", 14, 40, 20, 1,
                new[] { new PecaDaLinha(39, "X", PapelPeca.Inteiro) },
                regrasProprias: Array.Empty<IRegraDeModulacao>(),
                regrasGeraisDesligadas: new[] { "menos-compensadores" });

            var ids = RegistroDeRegras.DaLinha(linhaDeTeste).Select(regra => regra.Id).ToList();

            Assert.DoesNotContain("menos-compensadores", ids);
            Assert.Contains(new MenosPecas().Id, ids);
        }
    }
}
