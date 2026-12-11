using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using Xunit;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>Bloco de 34: a esquerda da família aponta para o nó ou a ponta livre; no batente, a direita aponta para ele.</summary>
    public class OrientacaoDasPecasTests
    {
        [Fact]
        public void BlocoDe34_NoFimDoTrecho_DaMeiaVolta_NoInicioNao()
        {
            var plano = PlanejadorComPrevisao.Planejar(PlantasComAberturas.Modular(), ConfiguracaoPrimeiraFiada.Fabrica(),
                                                       PlantasComAberturas.ProcessadasDaModular());
            var fiadas = plano.Linhas.SelectMany(linha => new[] { linha.PrimeiraFiada, linha.SegundaFiadaPrevista }).ToList();

            var vistos = new HashSet<int>();
            var noBatente = new HashSet<int>();
            foreach (var fiada in fiadas)
            {
                foreach (var peca in fiada.Pecas.Where(p => p.Peca.ComprimentoCm == 34))
                {
                    var lado = OrientacaoDasPecas.LadoDoNo(fiada, peca);
                    vistos.Add(lado);
                    var batente = OrientacaoDasPecas.LadoDoBatente(fiada, peca);
                    if (lado == 0) noBatente.Add(batente);
                    Assert.Equal(lado != 0 ? lado > 0 : batente < 0, OrientacaoDasPecas.MeiaVolta(fiada, peca));

                    var trecho = fiada.Entrada.Segmentos.Single(s => peca.CentroNaLinhaCm > s.InicioNaLinhaCm && peca.CentroNaLinhaCm < s.FimNaLinhaCm);
                    if (lado < 0) Assert.True(peca.InicioNaLinhaCm - trecho.InicioNaLinhaCm < 20, $"{peca} longe do início de {trecho}");
                    if (lado > 0) Assert.True(trecho.FimNaLinhaCm - peca.FimNaLinhaCm < 20, $"{peca} longe do fim de {trecho}");
                }

                // Outras peças nunca giram.
                Assert.All(fiada.Pecas.Where(p => p.Peca.ComprimentoCm != 34), p => Assert.False(OrientacaoDasPecas.MeiaVolta(fiada, p)));
            }

            Assert.Contains(-1, vistos);
            Assert.Contains(+1, vistos);
            Assert.True(noBatente.Overlaps(new[] { -1, +1 }), "nenhum 34 encostado em batente na planta modular");
        }
    }
}
