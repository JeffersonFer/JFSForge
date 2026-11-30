using JFSForge.Core.PrimeiraFiada.Aberturas;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>D24: compensadores nunca lado a lado, também nas aberturas; 4 e 9 mais raros.</summary>
    public class CompensadoresTests
    {
        private static readonly LinhaDeBlocos BlocosDe14 = RegistroDeLinhas.PorId(Linha14x39.Id)!;

        private static VaoNoSegmento Porta(double inicio, double fim) => new("p", TipoDeAbertura.Porta, inicio, fim, 0, 210, cortaAFiada: true);

        [Theory]
        [InlineData(5)]    // portas a 5, 10 e 15 cm do nó: antes aceitavam 4 + 9 colados
        [InlineData(10)]
        [InlineData(15)]
        [InlineData(23)]
        [InlineData(77)]
        public void NasAberturas_CompensadoresNuncaLadoALado(double distanciaDoNo)
        {
            foreach (var comprimento in new[] { 279.0, 289, 294, 304, 313 })
            {
                var segmento = new SegmentoDeModulacao(BlocosDe14, comprimento, TipoDePonta.Encontro, TipoDePonta.Encontro, "teste",
                                                       vaos: new[] { Porta(distanciaDoNo, distanciaDoNo + 91) });
                var escolhido = AvaliadorDeModulacao.Modular(segmento, ConfiguracaoPrimeiraFiada.Fabrica()).Escolhido;
                if (escolhido == null)
                    continue;

                var pecas = escolhido.Candidato.Pecas;
                for (var indice = 1; indice < pecas.Count; indice++)
                    Assert.False(pecas[indice].Cumpre(PapelPeca.Compensador) && pecas[indice - 1].Cumpre(PapelPeca.Compensador),
                        $"porta a {distanciaDoNo} cm, trecho de {comprimento} cm: {escolhido.Candidato.Resumo()}");
            }
        }

        [Fact]
        public void ConfiguracaoDoFormato4_CustosDeFabricaAntigosViramOsNovos_OsDoUsuarioFicam()
        {
            // 4 com os custos de fábrica antigos (10 / 5); 9 com o no trecho mudado pelo usuário (77) e o no vão antigo (10).
            const string json = """
                { "Versao": 4, "Linhas": { "14x39": { "Pecas": {
                    "4": { "NoTrecho": 10, "NoVao": 5 },
                    "9": { "NoTrecho": 77, "NoVao": 10 } } } } }
                """;

            var pecas = ConfiguracaoSerializador.DeJson(json).Configuracao.Linhas["14x39"].Pecas;
            var fabrica = Linha14x39.CustoDasPecas;

            Assert.Equal(fabrica.Da(4).NoTrecho, pecas[4].NoTrecho);
            Assert.Equal(fabrica.Da(4).NoVao, pecas[4].NoVao);
            Assert.Equal(77, pecas[9].NoTrecho);
            Assert.Equal(fabrica.Da(9).NoVao, pecas[9].NoVao);
        }

        [Fact]
        public void CompensadoresMaisRarosQueO34_EO9MaisRaroQueO4()
        {
            var tabela = Linha14x39.CustoDasPecas;
            Assert.True(tabela.Da(4).NoTrecho > tabela.Da(34).NoTrecho);
            Assert.True(tabela.Da(9).NoTrecho > tabela.Da(4).NoTrecho);
            Assert.True(tabela.Da(4).NoVao > 0 && tabela.Da(9).NoVao > tabela.Da(4).NoVao);
        }
    }
}
