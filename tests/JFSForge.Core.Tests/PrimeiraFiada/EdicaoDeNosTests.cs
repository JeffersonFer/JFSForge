using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Existentes;
using JFSForge.Core.PrimeiraFiada.Geometria;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using JFSForge.Core.PrimeiraFiada.Nos;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>D23: Edição de nós — que nós inverter e a 1ª fiada refeita com o nó invertido.</summary>
    public class EdicaoDeNosTests
    {
        private static EixoDeParede Parede(string id, double inicioX, double inicioY, double fimX, double fimY)
            => new(id, new Vetor2(inicioX, inicioY), new Vetor2(fimX, fimY), 14);

        /// <summary>Retângulo A (baixo), B (direita), C (cima), D (esquerda) com E no meio, em T com A e com C.</summary>
        private static EixoDeParede[] Planta() => new[]
        {
            Parede("A", 0, 0, 400, 0),
            Parede("B", 400, 0, 400, 300),
            Parede("C", 400, 300, 0, 300),
            Parede("D", 0, 300, 0, 0),
            Parede("E", 200, 0, 200, 300),
        };

        private static List<string> Nos(string paredeA, string paredeB)
            => NosParaInverter.Escolher(MontadorDeGrafo.Montar(Planta(), new Tolerancias()), paredeA, paredeB)
                .Select(no => $"{no.Tipo} {string.Join("", no.Paredes.OrderBy(id => id))}")
                .OrderBy(texto => texto)
                .ToList();

        [Fact]
        public void Escolher_ParedesQueSeEncontram_SoONoEntreElas()
        {
            Assert.Equal(new[] { "L AB" }, Nos("A", "B"));
            Assert.Equal(new[] { "T AE" }, Nos("E", "A"));
        }

        [Fact]
        public void Escolher_ParedesQueNaoSeEncontram_OsNosDeCadaUmaComAQueLigaAsDuas()
        {
            // B e D não se tocam; A e C encontram as duas.
            Assert.Equal(new[] { "L AB", "L AD", "L BC", "L CD" }, Nos("B", "D"));
        }

        [Fact]
        public void Escolher_ParedesSemLigacao_Nenhum()
        {
            var paredes = new[] { Parede("A", 0, 0, 400, 0), Parede("B", 0, 500, 400, 500) };
            Assert.Empty(NosParaInverter.Escolher(MontadorDeGrafo.Montar(paredes, new Tolerancias()), "A", "B"));
        }

        [Fact]
        public void EscolherEmSequencia_ParesSeguidosNaOrdemEDepoisOsQueFecham()
        {
            var grafo = MontadorDeGrafo.Montar(Planta(), new Tolerancias());
            string Texto(No no) => $"{no.Tipo} {string.Join("", no.Paredes.OrderBy(id => id))}";

            // A → B → C pelos cantos; D foi clicada por último e fecha com A e com C.
            var nos = NosParaInverter.EscolherEmSequencia(grafo, new[] { "A", "B", "C", "D" }).Select(Texto).ToList();
            Assert.Equal(new[] { "L AB", "L BC", "L CD", "L AD" }, nos);

            // Pares que não se encontram usam a parede que liga as duas; nó repetido entra uma vez.
            var comTerceira = NosParaInverter.EscolherEmSequencia(grafo, new[] { "B", "D", "A" }).Select(Texto).ToList();
            Assert.Equal(new[] { "L AB", "L AD", "L BC", "L CD" }, comTerceira.Take(4).OrderBy(texto => texto));
            Assert.Equal(comTerceira.Distinct().Count(), comTerceira.Count);
        }

        [Theory]
        [InlineData("L", "A", "B")]
        [InlineData("T", "A", "E")]
        public void Inverter_SoONoAlvoMuda(string tipo, string paredeA, string paredeB)
        {
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            var planta = Planta();
            var paredes = planta.ToDictionary(parede => parede.Id);

            // Modelo: a 1ª fiada de todas as paredes, lançada de uma vez.
            var original = PlanejadorComPrevisao.Planejar(planta, configuracao);
            var blocos = original.Linhas
                .SelectMany(linha => linha.PrimeiraFiada.Pecas.Select(peca => BlocoExistente.DaPeca(linha.PrimeiraFiada, peca)))
                .ToList();

            var alvo = NoAlvo.De(original.Grafo.Nos.Single(no => no.Tipo.ToString() == tipo && no.Paredes.Contains(paredeA) && no.Paredes.Contains(paredeB)));
            var processadas = alvo.Paredes.ToHashSet();

            var refeito = PlanejadorComPrevisao.Planejar(planta, configuracao, processadas,
                DecisaoComNoInvertido.Criar(alvo, paredes, blocos, configuracao));

            foreach (var noOriginal in original.Grafo.Nos.Where(no => no.Paredes.Any(processadas.Contains) && NosParaInverter.TemAmarracao(no)))
            {
                var noRefeito = refeito.Grafo.Nos.Single(no => NoAlvo.De(noOriginal).Corresponde(no, configuracao.Tolerancias));
                var antes = original.QuemPassa[noOriginal.Id];
                var depois = refeito.QuemPassa[noRefeito.Id];

                if (alvo.Corresponde(noOriginal, configuracao.Tolerancias))
                {
                    Assert.NotEmpty(depois);
                    Assert.Empty(antes.Intersect(depois));
                    Assert.Equal(noOriginal.Paredes.OrderBy(id => id), antes.Union(depois).OrderBy(id => id));
                }
                else
                {
                    Assert.Equal(antes.OrderBy(id => id), depois.OrderBy(id => id));
                }
            }
        }

        [Fact]
        public void Inverter_NoSemBlocos_InverteARegra()
        {
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            var planta = Planta();
            var paredes = planta.ToDictionary(parede => parede.Id);
            var grafo = MontadorDeGrafo.Montar(planta, configuracao.Tolerancias);
            var no = grafo.Nos.Single(no => no.Tipo == TipoDeNo.T && no.Paredes.Contains("A"));

            var decisao = DecisaoComNoInvertido.Criar(NoAlvo.De(no), paredes, new List<BlocoExistente>(), configuracao)(no);
            var pelaRegra = Core.PrimeiraFiada.Regras.QuemPassa.DecisaoDeQuemPassa.PorRegra(no, paredes, configuracao.QuemPassa);

            Assert.NotNull(decisao);
            Assert.Empty(decisao!.Intersect(pelaRegra));
            Assert.NotEmpty(decisao);
        }
    }
}
