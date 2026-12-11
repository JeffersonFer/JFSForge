using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Geometria;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using JFSForge.Core.PrimeiraFiada.Nos;
using Xunit;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>Cadeia pelos grupos: a cópia (fora do cálculo) passa nos nós dela onde o representante passou.</summary>
    public class DecisoesDasCopiasTests
    {
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void CopiaPassaOndeORepresentantePassou(bool copiaInvertida)
        {
            // R e a cópia C (paralelas, 300 cm) ligadas pela X nos dois cantos. R e X no cálculo; C só vizinha.
            var representante = new EixoDeParede("R", new Vetor2(0, 0), new Vetor2(300, 0), 14);
            var copia = copiaInvertida
                ? new EixoDeParede("C", new Vetor2(300, 200), new Vetor2(0, 200), 14)
                : new EixoDeParede("C", new Vetor2(0, 200), new Vetor2(300, 200), 14);
            var ligacao = new EixoDeParede("X", new Vetor2(0, 0), new Vetor2(0, 200), 14);
            var eixos = new[] { representante, copia, ligacao };
            var processadas = new HashSet<string> { "R", "X" };

            var plano = DecisoesDasCopias.Planejar(eixos, ConfiguracaoPrimeiraFiada.Fabrica(), processadas,
                new[] { new CopiaDeGrupo("C", "R", copiaInvertida) });

            bool Passa(string paredeId, Vetor2 posicao)
            {
                var no = plano.Grafo.Nos.Single(no => no.Posicao.DistanciaAte(posicao) < 1);
                return plano.QuemPassa[no.Id].Contains(paredeId);
            }

            Assert.Equal(Passa("R", new Vetor2(0, 0)), Passa("C", new Vetor2(0, 200)));
        }

        [Fact]
        public void DuasCopiasDeGruposDiferentesNoMesmoNo_OSegundoGrupoRespeitaOPrimeiro()
        {
            // Caso da PAR50: a cópia CA (grupo A) e a cópia CB (grupo B) se encontram num L, as duas fora do cálculo.
            // Grupo A resolve primeiro (RA, canto com X1); o grupo B tem que respeitar: no L das cópias só uma passa,
            // então RB (canto com X2) decide o contrário de RA.
            var eixos = new[]
            {
                new EixoDeParede("RA", new Vetor2(0, 0), new Vetor2(300, 0), 14),
                new EixoDeParede("X1", new Vetor2(0, 0), new Vetor2(0, -200), 14),
                new EixoDeParede("CA", new Vetor2(1000, 0), new Vetor2(1300, 0), 14),
                new EixoDeParede("RB", new Vetor2(500, 500), new Vetor2(500, 700), 14),
                new EixoDeParede("X2", new Vetor2(500, 500), new Vetor2(800, 500), 14),
                new EixoDeParede("CB", new Vetor2(1000, 0), new Vetor2(1000, 200), 14),
            };
            var processadas = new HashSet<string> { "RA", "X1", "RB", "X2" };
            var copias = new[] { new CopiaDeGrupo("CA", "RA", false), new CopiaDeGrupo("CB", "RB", false) };

            var plano = DecisoesDasCopias.Planejar(eixos, ConfiguracaoPrimeiraFiada.Fabrica(), processadas, copias);

            bool Passa(string paredeId, Vetor2 posicao)
                => plano.QuemPassa[plano.Grafo.Nos.Single(no => no.Posicao.DistanciaAte(posicao) < 1).Id].Contains(paredeId);

            Assert.NotEqual(Passa("RA", new Vetor2(0, 0)), Passa("RB", new Vetor2(500, 500)));
        }

        [Fact]
        public void SemCopias_DevolveOPlanoNormal()
        {
            var eixos = new[]
            {
                new EixoDeParede("R", new Vetor2(0, 0), new Vetor2(300, 0), 14),
                new EixoDeParede("X", new Vetor2(0, 0), new Vetor2(0, 200), 14),
            };
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            var processadas = new HashSet<string> { "R", "X" };

            var comCadeia = DecisoesDasCopias.Planejar(eixos, configuracao, processadas, Array.Empty<CopiaDeGrupo>());
            var normal = PlanejadorComPrevisao.Planejar(eixos, configuracao, processadas);

            Assert.Equal(normal.CustoTotal, comCadeia.CustoTotal, 6);
        }
    }
}
