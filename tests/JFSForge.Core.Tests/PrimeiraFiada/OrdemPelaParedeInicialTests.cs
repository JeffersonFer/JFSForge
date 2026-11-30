using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Geometria;
using JFSForge.Core.PrimeiraFiada.Nos;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>D21: ordem das paredes espalhando a partir da parede inicial, pelos encontros.</summary>
    public class OrdemPelaParedeInicialTests
    {
        private static EixoDeParede Parede(string id, double inicioX, double inicioY, double fimX, double fimY)
            => new(id, new Vetor2(inicioX, inicioY), new Vetor2(fimX, fimY), 14);

        private static List<string> Ordem(string inicial, params EixoDeParede[] paredes)
            => OrdemPelaParedeInicial.Calcular(paredes, inicial, new Tolerancias());

        [Fact]
        public void Corrente_EspalhaPelosEncontros()
        {
            // A ─ B ─ C ─ D em "zigue-zague" de cantos L.
            var paredes = new[]
            {
                Parede("A", 0, 0, 300, 0),
                Parede("B", 300, 0, 300, 300),
                Parede("C", 300, 300, 600, 300),
                Parede("D", 600, 300, 600, 600),
            };

            Assert.Equal(new[] { "C", "B", "D", "A" }, Ordem("C", paredes));
            Assert.Equal(new[] { "A", "B", "C", "D" }, Ordem("A", paredes));
        }

        [Fact]
        public void T_VizinhasNaOrdemDosEncontrosAoLongoDaParede()
        {
            // A horizontal comprida; C nasce em x=500, B em x=100 (ambas para cima); E encosta só em C.
            var paredes = new[]
            {
                Parede("A", 0, 0, 600, 0),
                Parede("C", 500, 0, 500, 300),
                Parede("B", 100, 0, 100, 300),
                Parede("E", 500, 300, 800, 300),
            };

            Assert.Equal(new[] { "A", "B", "C", "E" }, Ordem("A", paredes));
        }

        [Fact]
        public void GrupoSolto_ContinuaPelaParedeMaisPerto()
        {
            var paredes = new[]
            {
                Parede("A", 0, 0, 300, 0),
                Parede("Longe", 5000, 0, 5300, 0),
                Parede("Perto", 600, 0, 900, 0),
            };

            Assert.Equal(new[] { "A", "Perto", "Longe" }, Ordem("A", paredes));
        }
    }
}
