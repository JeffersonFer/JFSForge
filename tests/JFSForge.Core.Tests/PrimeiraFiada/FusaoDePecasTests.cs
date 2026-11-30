using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>D25: 34 ao lado de 4 vira um 39, sempre.</summary>
    public class FusaoDePecasTests
    {
        private static readonly LinhaDeBlocos BlocosDe14 = RegistroDeLinhas.PorId(Linha14x39.Id)!;

        private static PecaDaLinha Peca(int comprimento) => BlocosDe14.PorComprimento(comprimento)!;

        private static SegmentoDeModulacao Segmento(double comprimento)
            => new(BlocosDe14, comprimento, TipoDePonta.Encontro, TipoDePonta.Encontro, "teste");

        [Fact]
        public void TrintaEQuatroAoLadoDeQuatro_ViraTrintaENove_NasDuasOrdens()
        {
            var candidato = new Candidato(Segmento(159), new[] { Peca(39), Peca(34), Peca(4), Peca(39), Peca(4), Peca(34) });

            Assert.Equal(new[] { 39, 39, 39, 39 }, candidato.Pecas.Select(peca => peca.ComprimentoCm));
            Assert.Equal(new[] { 1.0, 1.0, 1.0 }, candidato.LarguraDasJuntas);
            Assert.Equal(159, candidato.ComprimentoOcupadoCm, 6);
        }

        [Fact]
        public void JuntaDiferenteEntreAsDuas_VaiParaAJuntaSeguinte_NadaMaisSaiDoLugar()
        {
            // 34 + junta de 2 + 4 + junta de 1 + 39: o 39 novo começa no 0 e o 39 de depois continua em 41.
            var candidato = Candidato.ComJuntas(Segmento(80), new[] { Peca(34), Peca(4), Peca(39) }, new[] { 2.0, 1.0 });

            Assert.Equal(new[] { 39, 39 }, candidato.Pecas.Select(peca => peca.ComprimentoCm));
            Assert.Equal(new[] { 0.0, 41.0 }, candidato.Posicionadas().Select(peca => peca.InicioCm));
            Assert.Equal(80, candidato.ComprimentoOcupadoCm, 6);
        }

        [Fact]
        public void PlantaModular_NenhumTrintaEQuatroEncostadoNumQuatro_NaPrimeiraNemNaSegunda()
        {
            var plano = PlanejadorComPrevisao.Planejar(PlantasComAberturas.Modular(), ConfiguracaoPrimeiraFiada.Fabrica(),
                                                       PlantasComAberturas.ProcessadasDaModular());

            foreach (var linha in plano.Linhas)
            foreach (var fiada in new[] { linha.PrimeiraFiada, linha.SegundaFiadaPrevista })
            {
                var pecas = fiada.Pecas.OrderBy(peca => peca.InicioNaLinhaCm).ToList();
                for (var indice = 1; indice < pecas.Count; indice++)
                {
                    var anterior = pecas[indice - 1];
                    var atual = pecas[indice];
                    var encostadas = atual.InicioNaLinhaCm - (anterior.InicioNaLinhaCm + anterior.Peca.ComprimentoCm) < 3;
                    var par = new[] { anterior.Peca.ComprimentoCm, atual.Peca.ComprimentoCm }.OrderBy(comprimento => comprimento).ToArray();
                    Assert.False(encostadas && par[0] == 4 && par[1] == 34,
                        $"linha {linha.Linha.Id}: 34 e 4 encostados em {anterior.InicioNaLinhaCm:0.#} cm");
                }
            }
        }

        [Theory]
        [InlineData(TipoDePonta.Canto, TipoDePonta.Encontro)]
        [InlineData(TipoDePonta.Canto, TipoDePonta.Canto)]
        [InlineData(TipoDePonta.PecaFixa, TipoDePonta.Encontro)]
        [InlineData(TipoDePonta.Encontro, TipoDePonta.Livre)]
        public void Modulacao_NuncaEscolheTrintaEQuatroAoLadoDeQuatro(TipoDePonta inicio, TipoDePonta fim)
        {
            for (var comprimento = 80.0; comprimento <= 400; comprimento += 5)
            {
                var escolhido = AvaliadorDeModulacao.Modular(new SegmentoDeModulacao(BlocosDe14, comprimento, inicio, fim, "teste"),
                                                             ConfiguracaoPrimeiraFiada.Fabrica()).Escolhido;
                if (escolhido == null)
                    continue;

                var pecas = escolhido.Candidato.Pecas;
                for (var indice = 1; indice < pecas.Count; indice++)
                    Assert.False(new[] { pecas[indice - 1].ComprimentoCm, pecas[indice].ComprimentoCm }.OrderBy(valor => valor).SequenceEqual(new[] { 4, 34 }),
                        $"{comprimento} cm: {escolhido.Candidato.Resumo()}");
            }
        }
    }
}
