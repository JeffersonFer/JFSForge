using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Existentes;
using JFSForge.Core.PrimeiraFiada.Geometria;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using JFSForge.Core.PrimeiraFiada.Nos;
using Xunit.Abstractions;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>Etapa 5d: blocos das vizinhas como restrição de quem passa (D5).</summary>
    public class ExistentesTests
    {
        private readonly ITestOutputHelper saida;

        public ExistentesTests(ITestOutputHelper saida)
        {
            this.saida = saida;
        }

        private static EixoDeParede Parede(string id, double inicioX, double inicioY, double fimX, double fimY)
            => new(id, new Vetor2(inicioX, inicioY), new Vetor2(fimX, fimY), 14, long.Parse(id));

        /// <summary>Planta modular do teste no Revit (relativa ao canto de baixo à esquerda).</summary>
        private static EixoDeParede[] PlantaModularDoRevit() => new[]
        {
            Parede("1136436", 0, 245, 450, 245), Parede("1136437", 450, 245, 450, 0),
            Parede("1136438", 450, 0, 0, 0), Parede("1136439", 0, 0, 0, 245),
            Parede("1136440", 225, 245, 225, 155), Parede("1136441", 225, 155, 450, 155),
            Parede("1136442", 115, 0, 115, 345), Parede("1136443", 115, 345, 282, 345),
        };

        /// <summary>
        /// Simula o usuário rodando o comando numa parede de cada vez, na ordem dada: cada rodada enxerga os blocos
        /// da 1ª fiada lançados pelas anteriores.
        /// </summary>
        private static (List<BlocoExistente> blocos, Dictionary<string, List<(string rodada, string passa)>> decisoes)
            RodarParedePorParede(EixoDeParede[] paredes, IEnumerable<string> ordem)
        {
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            var paredesPorId = paredes.ToDictionary(parede => parede.Id);
            var blocos = new List<BlocoExistente>();
            var decisoes = new Dictionary<string, List<(string, string)>>();

            foreach (var paredeId in ordem)
            {
                var processadas = new HashSet<string> { paredeId };
                var blocosAteAqui = blocos.ToList();

                var plano = PlanejadorComPrevisao.Planejar(paredes, configuracao, processadas,
                    decisoesFixas: no => DecisaoPorBlocosExistentes.QuemPassa(no, paredesPorId, blocosAteAqui, processadas, configuracao.Tolerancias));

                foreach (var no in plano.Grafo.Nos.Where(no => no.Paredes.Contains(paredeId) && no.Bracos.Count > 1))
                {
                    var chave = $"{no.Tipo} {no.Posicao}";
                    if (!decisoes.ContainsKey(chave))
                        decisoes[chave] = new();
                    decisoes[chave].Add((paredeId, string.Join("+", plano.QuemPassa[no.Id].OrderBy(id => id))));
                }

                foreach (var linha in plano.Linhas)
                foreach (var peca in linha.PrimeiraFiada.Pecas.Where(peca => peca.ParedeId == paredeId))
                    blocos.Add(BlocoExistente.DaPeca(linha.PrimeiraFiada, peca));
            }

            return (blocos, decisoes);
        }

        /// <summary>Área de sobreposição de dois blocos alinhados aos eixos X/Y (as plantas de teste são ortogonais).</summary>
        private static double AreaSobreposta(BlocoExistente primeiro, BlocoExistente segundo)
        {
            static (double minX, double maxX, double minY, double maxY) Caixa(BlocoExistente bloco)
            {
                var meioX = Math.Abs(bloco.Direcao.X) > 0.5 ? bloco.ComprimentoCm / 2 : bloco.LarguraCm / 2;
                var meioY = Math.Abs(bloco.Direcao.X) > 0.5 ? bloco.LarguraCm / 2 : bloco.ComprimentoCm / 2;
                return (bloco.Centro.X - meioX, bloco.Centro.X + meioX, bloco.Centro.Y - meioY, bloco.Centro.Y + meioY);
            }

            var caixaDoPrimeiro = Caixa(primeiro);
            var caixaDoSegundo = Caixa(segundo);
            var larguraComum = Math.Min(caixaDoPrimeiro.maxX, caixaDoSegundo.maxX) - Math.Max(caixaDoPrimeiro.minX, caixaDoSegundo.minX);
            var alturaComum = Math.Min(caixaDoPrimeiro.maxY, caixaDoSegundo.maxY) - Math.Max(caixaDoPrimeiro.minY, caixaDoSegundo.minY);
            return larguraComum > 0 && alturaComum > 0 ? larguraComum * alturaComum : 0;
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ParedePorParede_TodasAsRodadasConcordamENaoHaSobreposicao(bool ordemInvertida)
        {
            var paredes = PlantaModularDoRevit();
            var ordem = paredes.Select(parede => parede.Id);
            if (ordemInvertida)
                ordem = ordem.Reverse();

            var (blocos, decisoes) = RodarParedePorParede(paredes, ordem);

            foreach (var (no, decisoesDoNo) in decisoes)
                saida.WriteLine($"{no}: {string.Join(" | ", decisoesDoNo.Select(decisao => $"rodando {decisao.rodada}: passa {decisao.passa}"))}");

            Assert.All(decisoes, decisao => Assert.Single(decisao.Value.Select(item => item.passa).Distinct()));

            for (var primeiro = 0; primeiro < blocos.Count; primeiro++)
            for (var segundo = primeiro + 1; segundo < blocos.Count; segundo++)
                Assert.True(AreaSobreposta(blocos[primeiro], blocos[segundo]) < 1,
                    $"Blocos sobrepostos: {blocos[primeiro]} e {blocos[segundo]}");
        }

        [Theory]
        [InlineData("1136436")]  // parede de cima: L, T e cruz
        [InlineData("1136442")]  // parede que cruza
        [InlineData("1136440")]  // parede curta entre T e L
        public void RefazerUmaParede_ApagaSoOsBlocosDelaERefazIgual(string paredeRefeita)
        {
            // Fluxo do usuário: lança tudo parede por parede, depois roda de novo numa parede (5c, D4):
            // os blocos dela saem, os das vizinhas ficam e mandam nos encontros.
            var paredes = PlantaModularDoRevit();
            var paredesPorId = paredes.ToDictionary(parede => parede.Id);
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            var (blocos, _) = RodarParedePorParede(paredes, paredes.Select(parede => parede.Id));

            var porParede = BlocoExistente.PorParede(blocos, paredesPorId, configuracao.Tolerancias);
            var blocosAntesDaParede = porParede[paredeRefeita];
            var blocosQueFicam = blocos.Except(blocosAntesDaParede).ToList();
            var processadas = new HashSet<string> { paredeRefeita };

            var plano = PlanejadorComPrevisao.Planejar(paredes, configuracao, processadas,
                decisoesFixas: no => DecisaoPorBlocosExistentes.QuemPassa(no, paredesPorId, blocosQueFicam, processadas, configuracao.Tolerancias));

            var blocosRefeitos = plano.Linhas
                .SelectMany(linha => linha.PrimeiraFiada.Pecas.Where(peca => peca.ParedeId == paredeRefeita)
                                                                .Select(peca => BlocoExistente.DaPeca(linha.PrimeiraFiada, peca)))
                .ToList();

            // Refeita igual: mesmas peças nos mesmos lugares.
            string Assinatura(BlocoExistente bloco) => $"{bloco.ComprimentoCm}@{bloco.Centro.X:0.#},{bloco.Centro.Y:0.#}";
            Assert.Equal(blocosAntesDaParede.Select(Assinatura).OrderBy(texto => texto), blocosRefeitos.Select(Assinatura).OrderBy(texto => texto));

            // E nada sobrepõe os blocos que ficaram.
            foreach (var refeito in blocosRefeitos)
            foreach (var queFicou in blocosQueFicam)
                Assert.True(AreaSobreposta(refeito, queFicou) < 1, $"Sobreposição: {refeito} e {queFicou}");
        }

        [Fact]
        public void PorParede_AgrupaPeloDonoGeometrico()
        {
            var paredes = new[] { Parede("1", 0, 0, 300, 0), Parede("2", 0, 0, 0, 200) };
            var paredesPorId = paredes.ToDictionary(parede => parede.Id);
            var quinaDaHorizontal = new BlocoExistente(new Vetor2(10, 0), new Vetor2(1, 0), 34, 14, "a");
            var primeiroDaVertical = new BlocoExistente(new Vetor2(0, 27.5), new Vetor2(0, 1), 39, 14, "b");
            var longeDeTudo = new BlocoExistente(new Vetor2(500, 500), new Vetor2(1, 0), 39, 14, "c");

            var porParede = BlocoExistente.PorParede(new[] { quinaDaHorizontal, primeiroDaVertical, longeDeTudo }, paredesPorId, new Tolerancias());

            Assert.Equal(new[] { "a" }, porParede["1"].Select(bloco => bloco.Identificador));
            Assert.Equal(new[] { "b" }, porParede["2"].Select(bloco => bloco.Identificador));
            Assert.Equal(2, porParede.Count);
        }

        [Fact]
        public void VizinhaQuePassaNoT_ParedeProcessadaSeAdapta()
        {
            // Cabeça já lançada com a peça de T; ao processar o pé, quem passa é a cabeça.
            var paredes = new[] { Parede("1", 0, 0, 400, 0), Parede("2", 200, 0, 200, 200) };
            var paredesPorId = paredes.ToDictionary(parede => parede.Id);
            var tolerancias = new Tolerancias();
            var no = PlanejadorComPrevisao.Planejar(paredes, ConfiguracaoPrimeiraFiada.Fabrica()).Grafo.Nos.Single(no => no.Bracos.Count > 1);

            var pecaDeT = new BlocoExistente(new Vetor2(200, 0), new Vetor2(1, 0), 54, 14);
            Assert.Equal(new[] { "1" }, DecisaoPorBlocosExistentes.QuemPassa(no, paredesPorId, new[] { pecaDeT }, new HashSet<string> { "2" }, tolerancias));

            // Sem blocos da vizinha no encontro: livre.
            var blocoLonge = new BlocoExistente(new Vetor2(20, 0), new Vetor2(1, 0), 39, 14);
            Assert.Null(DecisaoPorBlocosExistentes.QuemPassa(no, paredesPorId, new[] { blocoLonge }, new HashSet<string> { "2" }, tolerancias));
        }

        [Fact]
        public void VizinhaQueParouNoCanto_ParedeProcessadaPassa()
        {
            // A vertical já tem blocos que param na face da horizontal: a horizontal (processada) passa.
            var paredes = new[] { Parede("1", 0, 0, 300, 0), Parede("2", 0, 0, 0, 200) };
            var paredesPorId = paredes.ToDictionary(parede => parede.Id);
            var no = PlanejadorComPrevisao.Planejar(paredes, ConfiguracaoPrimeiraFiada.Fabrica()).Grafo.Nos.Single(no => no.Bracos.Count > 1);

            // Primeiro bloco da vertical começa em y = 8 (face 7 + junta 1): centro em 8 + 19,5.
            var primeiroBlocoDaVertical = new BlocoExistente(new Vetor2(0, 27.5), new Vetor2(0, 1), 39, 14);
            Assert.Equal(new[] { "1" }, DecisaoPorBlocosExistentes.QuemPassa(no, paredesPorId, new[] { primeiroBlocoDaVertical },
                new HashSet<string> { "1" }, new Tolerancias()));
        }

        [Fact]
        public void BlocoQuadradoNaoMudaDeDono()
        {
            // Bloco 39 da horizontal encostado no canto não é reconhecido pela vertical (não é paralelo).
            var paredes = new[] { Parede("1", 0, 0, 300, 0), Parede("2", 0, 0, 0, 200) };
            var paredesPorId = paredes.ToDictionary(parede => parede.Id);
            var bloco = new BlocoExistente(new Vetor2(10, 0), new Vetor2(1, 0), 34, 14);

            Assert.Equal("1", DecisaoPorBlocosExistentes.Dono(bloco, new[] { "1", "2" }, paredesPorId, new Tolerancias()));
        }
    }
}
