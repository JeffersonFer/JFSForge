using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using JFSForge.Core.PrimeiraFiada.Regras;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    public class ModulacaoTests
    {
        private static readonly LinhaDeBlocos L14 = RegistroDeLinhas.PorId(Linha14.Id)!;
        private static readonly LinhaDeBlocos L19 = RegistroDeLinhas.PorId(Linha19.Id)!;

        private static ResultadoDaModulacao Modular(LinhaDeBlocos linha, double comprimento, TipoDePonta ini, TipoDePonta fim,
                                                    ConfiguracaoPrimeiraFiada? config = null)
            => AvaliadorDeModulacao.Modular(new SegmentoDeModulacao(linha, comprimento, ini, fim, "teste"), config ?? ConfiguracaoPrimeiraFiada.Fabrica());

        private static int[] Comprimentos(ResultadoDaModulacao r)
            => r.Escolhido!.Candidato.Pecas.Select(p => p.ComprimentoCm).ToArray();

        [Fact]
        public void SoInteiros_QuandoFechaNoModulo()
        {
            // 7 × 39 + 6 juntas = 279
            var r = Modular(L14, 279, TipoDePonta.Encontro, TipoDePonta.Encontro);

            Assert.Equal(Enumerable.Repeat(39, 7), Comprimentos(r));
            Assert.Equal(0, r.Escolhido!.Candidato.FolgaTotalCm);
        }

        [Fact]
        public void CantoNoInicio_EncontroNoFim()
        {
            // 34 + 7 × 39 + 7 juntas = 314 (exemplo do D15: passa num canto, para no outro)
            var r = Modular(L14, 314, TipoDePonta.Canto, TipoDePonta.Encontro);

            Assert.Equal(new[] { 34 }.Concat(Enumerable.Repeat(39, 7)), Comprimentos(r));
        }

        [Fact]
        public void CantoNasDuasPontas_MeioBlocoNumaPontaENaoNoMiolo()
        {
            // 34 + 34 + 19 + 6 × 39 + 8 juntas = 329 (exemplo do D15: passa nos dois cantos)
            var r = Modular(L14, 329, TipoDePonta.Canto, TipoDePonta.Canto);
            var c = r.Escolhido!.Candidato;
            var pecas = Comprimentos(r);

            Assert.Equal(34, pecas[0]);
            Assert.Equal(34, pecas[^1]);
            Assert.Single(pecas, 19);
            Assert.DoesNotContain(pecas, p => p < 14);

            var indice19 = Array.IndexOf(pecas, 19);
            Assert.False(c.EstaNoMiolo(indice19));
        }

        [Fact]
        public void MeioBlocoVaiParaUmaPonta()
        {
            // 7 × 39 + 19 + 7 juntas = 299
            var r = Modular(L14, 299, TipoDePonta.Encontro, TipoDePonta.Encontro);
            var pecas = Comprimentos(r);

            Assert.Single(pecas, 19);
            Assert.True(pecas[0] == 19 || pecas[^1] == 19);
        }

        [Fact]
        public void CompensadorUnicoNaPonta()
        {
            // 7 × 39 + 4 + 7 juntas = 284
            var r = Modular(L14, 284, TipoDePonta.Livre, TipoDePonta.Encontro);
            var pecas = Comprimentos(r);

            Assert.Single(pecas, 4);
            Assert.True(pecas[0] == 4 || pecas[^1] == 4);
            Assert.Contains(r.Escolhido!.Parcelas, p => p.RegraId == "menos-compensadores");
        }

        [Fact]
        public void TrechoReto_NaoUsaPecaDeCantoNemDeTComoEnchimento()
        {
            // Sem a regra 15, o 54 entrava no lugar do compensador.
            var r = Modular(L14, 284, TipoDePonta.Encontro, TipoDePonta.Encontro);
            var pecas = Comprimentos(r);

            Assert.DoesNotContain(54, pecas);
            Assert.DoesNotContain(34, pecas);
        }

        [Fact]
        public void ForaDoModulo_FolgaFicaNaPontaLivre()
        {
            // 2 × 39 + 1 junta = 79; sobram 2 cm (nenhuma combinação fecha 81 exatamente).
            var r = Modular(L14, 81, TipoDePonta.Livre, TipoDePonta.Encontro);
            var c = r.Escolhido!.Candidato;

            Assert.Equal(new[] { 39, 39 }, Comprimentos(r));
            Assert.Equal(2, c.FolgaInicioCm, 6);
            Assert.Equal(0, c.FolgaFimCm, 6);
            Assert.Contains(r.Escolhido.Parcelas, p => p.RegraId == "folga-minima");
        }

        [Fact]
        public void ForaDoModulo_SemPontaLivreNaoFechaEAvisa()
        {
            var r = Modular(L14, 81, TipoDePonta.Encontro, TipoDePonta.Encontro);

            Assert.Null(r.Escolhido);
            Assert.Contains(r.Avisos, a => a.Contains("sem modulação"));
        }

        [Fact]
        public void ForaDoModulo_NaoLancar()
        {
            var config = ConfiguracaoPrimeiraFiada.Fabrica();
            config.ForaDoModulo.Comportamento = ComportamentoForaDoModulo.NaoLancar;

            var r = Modular(L14, 81, TipoDePonta.Livre, TipoDePonta.Encontro, config);

            Assert.Null(r.Escolhido);
            Assert.Single(r.Avisos);
        }

        [Fact]
        public void ForaDoModulo_DistribuirNasJuntas()
        {
            var config = ConfiguracaoPrimeiraFiada.Fabrica();
            config.ForaDoModulo.Comportamento = ComportamentoForaDoModulo.DistribuirNasJuntas;

            // 7 × 39 + 6 juntas = 279; sobra 1 cm em 6 juntas.
            var r = Modular(L14, 280, TipoDePonta.Encontro, TipoDePonta.Encontro, config);
            var c = r.Escolhido!.Candidato;

            Assert.Equal(Enumerable.Repeat(39, 7), Comprimentos(r));
            Assert.Equal(1.0 / 6, c.AcrescimoPorJuntaCm, 6);
            Assert.Equal(280, c.ComprimentoOcupadoCm, 6);
        }

        [Fact]
        public void Linha19_UsaOInteiroComoPecaDeCanto()
        {
            var r = Modular(L19, 279, TipoDePonta.Canto, TipoDePonta.Encontro);

            Assert.Equal(Enumerable.Repeat(39, 7), Comprimentos(r));
        }

        [Fact]
        public void RestricaoDeCanto_EliminaQuandoNaoCabeAPecaDeCanto()
        {
            var r = Modular(L14, 19, TipoDePonta.Canto, TipoDePonta.Encontro);

            Assert.Null(r.Escolhido);
            Assert.True(r.EliminacoesPorRegra.ContainsKey("canto-na-ponta-que-passa"));
        }

        [Fact]
        public void RegraDesligadaNaConfiguracaoNaoSeAplica()
        {
            var config = ConfiguracaoPrimeiraFiada.Fabrica();
            config.Regras["canto-na-ponta-que-passa"] = new AjusteDeRegra { Ligada = false };

            var r = Modular(L14, 19, TipoDePonta.Canto, TipoDePonta.Encontro, config);

            Assert.Equal(new[] { 19 }, Comprimentos(r));
        }

        [Fact]
        public void PesoDaConfiguracaoMultiplicaOPesoDeFabrica()
        {
            var config = ConfiguracaoPrimeiraFiada.Fabrica();
            config.Regras["menos-compensadores"] = new AjusteDeRegra { Peso = 3 };

            var r = Modular(L14, 284, TipoDePonta.Livre, TipoDePonta.Encontro, config);
            var parcela = r.Escolhido!.Parcelas.Single(p => p.RegraId == "menos-compensadores");

            Assert.Equal(1 * new Core.PrimeiraFiada.Regras.Gerais.MenosCompensadores().PesoDeFabrica * 3, parcela.Custo, 6);
        }

        [Fact]
        public void SegmentoVazio()
        {
            var r = Modular(L14, 0, TipoDePonta.Encontro, TipoDePonta.Encontro);

            Assert.NotNull(r.Escolhido);
            Assert.Empty(r.Escolhido!.Candidato.Pecas);
            Assert.Empty(r.Avisos);
        }

        [Fact]
        public void ResultadoEhDeterministico()
        {
            var a = Modular(L14, 329, TipoDePonta.Canto, TipoDePonta.Canto).Escolhido!.Candidato.Resumo();
            var b = Modular(L14, 329, TipoDePonta.Canto, TipoDePonta.Canto).Escolhido!.Candidato.Resumo();

            Assert.Equal(a, b);
        }

        [Fact]
        public void PosicoesDasPecasRespeitamAJunta()
        {
            var r = Modular(L14, 314, TipoDePonta.Canto, TipoDePonta.Encontro);
            var posicoes = r.Escolhido!.Candidato.Posicionadas();

            Assert.Equal(0, posicoes[0].InicioCm, 6);
            for (var i = 1; i < posicoes.Count; i++)
                Assert.Equal(posicoes[i - 1].FimCm + 1, posicoes[i].InicioCm, 6);
            Assert.Equal(314, posicoes[^1].FimCm, 6);
        }

        [Fact]
        public void Registro_IdsUnicosENaoVazios()
        {
            var ids = RegistroDeRegras.Todas().Select(r => r.Id).ToList();

            Assert.All(ids, id => Assert.False(string.IsNullOrWhiteSpace(id)));
            Assert.Equal(ids.Count, ids.Distinct().Count());
        }

        [Fact]
        public void Registro_LinhaPodeDesligarRegraGeralEAcrescentarPropria()
        {
            var propria = new Core.PrimeiraFiada.Regras.Gerais.MenosPecas();
            var linha = new LinhaDeBlocos("T", "Teste", 14, 40, 20, 1,
                new[] { new PecaDaLinha(39, "X", PapelPeca.Inteiro) },
                regrasProprias: Array.Empty<IRegraDeModulacao>(),
                regrasGeraisDesligadas: new[] { "menos-compensadores" });

            var ids = RegistroDeRegras.DaLinha(linha).Select(r => r.Id).ToList();

            Assert.DoesNotContain("menos-compensadores", ids);
            Assert.Contains(propria.Id, ids);
        }
    }
}
