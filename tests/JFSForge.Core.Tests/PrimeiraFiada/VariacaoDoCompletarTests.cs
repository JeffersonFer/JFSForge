using JFSForge.Core.PrimeiraFiada.Completar;
using Xunit;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>Variações do Completar: chave (altura + lajes), gravar e trazer de volta, gravação que não vale mais.</summary>
    public class VariacaoDoCompletarTests
    {
        private static InterferenciaDoCard Laje(string id, double baseCm, double topoCm, string modo = "cortar") =>
            new(id, "Laje", topoCm - baseCm, baseCm, topoCm, false, 300, 300, modo);

        private static CardDeAltura Card(double alturaCm, params InterferenciaDoCard[] interferencias) => new(
            "c1", alturaCm, new[] { new ParedeDoCard("1", "P1") }, false, 20, 1, 12, 4, true,
            new[] { new FiadaDoCard("normal", 0), new FiadaDoCard("normal", 0), new FiadaDoCard("bloco11", 0) },
            interferencias);

        [Fact]
        public void Mesma_altura_e_mesmas_lajes_dao_a_mesma_chave_mesmo_com_outros_ids_e_repetidas()
        {
            var a = Card(272, Laje("1:10", 250, 262));
            var b = Card(272.04, Laje("2:99", 250.02, 262), Laje("3:98", 250, 262));
            Assert.Equal(VariacaoDoCompletar.Chave(a), VariacaoDoCompletar.Chave(b));
        }

        [Fact]
        public void Outra_altura_ou_outra_laje_muda_a_chave()
        {
            var a = Card(272, Laje("1:10", 250, 262));
            Assert.NotEqual(VariacaoDoCompletar.Chave(a), VariacaoDoCompletar.Chave(Card(280, Laje("1:10", 250, 262))));
            Assert.NotEqual(VariacaoDoCompletar.Chave(a), VariacaoDoCompletar.Chave(Card(272, Laje("1:10", 240, 252))));
            Assert.NotEqual(VariacaoDoCompletar.Chave(a), VariacaoDoCompletar.Chave(Card(272)));
        }

        [Fact]
        public void Gravada_volta_com_a_pilha_e_o_modo_pela_assinatura_e_guarda_a_sugestao()
        {
            var feito = Card(272, Laje("1:10", 250, 262));
            var pilha = new[] { new FiadaDoCard("normal", 0), new FiadaDoCard("normal", 0), new FiadaDoCard("custom", 7) };
            var gravada = VariacaoDoCompletar.Gravar(feito, pilha,
                new Dictionary<string, ModoDeInterferencia> { ["1:10"] = ModoDeInterferencia.Nascer });

            var outra = VariacaoDoCompletar.Aplicar(Card(272, Laje("5:77", 250, 262)), gravada);

            Assert.True(outra.Gravada);
            Assert.Equal("custom", outra.Fiadas[2].tipo);
            Assert.Equal("bloco11", outra.FiadasSugeridas[2].tipo);
            Assert.Equal("nascer", outra.Interferencias[0].Modo);
            Assert.Equal("cortar", outra.Interferencias[0].ModoSugerido);
        }

        [Fact]
        public void Gravacao_feita_com_outra_altura_de_fiada_ou_com_bloco_de_11_desligado_nao_vale()
        {
            var card = Card(272);
            var gravada = VariacaoDoCompletar.Gravar(card, card.Fiadas, new Dictionary<string, ModoDeInterferencia>());
            Assert.True(VariacaoDoCompletar.Aplicar(card, gravada).Gravada);

            Assert.False(VariacaoDoCompletar.Aplicar(card with { AlturaDaFiadaCm = 25 }, gravada).Gravada);
            Assert.False(VariacaoDoCompletar.Aplicar(card with { ConsiderarBlocoDe11 = false }, gravada).Gravada);
            Assert.False(VariacaoDoCompletar.Aplicar(card, null).Gravada);
        }
    }
}
