using JFSForge.Core.PrimeiraFiada.Aberturas;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Existentes;
using JFSForge.Core.PrimeiraFiada.Geometria;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using JFSForge.Core.PrimeiraFiada.Nos;
using Xunit;
using Xunit.Abstractions;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>
    /// 2ª fiada com portas e janelas consideradas (D18 + D17): a defasagem vence o ajuste nos batentes — junta a prumo
    /// com a 1ª só em último caso. Caso real: PAR4 (leitura de parede de 10/12/2026), 520 cm, duas janelas de 121 cm,
    /// T nas duas pontas e no meio; a 1ª foi lançada com "considerar portas e janelas" desligado, a 2ª com ele ligado.
    /// </summary>
    public class SegundaFiadaComJanelasTests
    {
        private readonly ITestOutputHelper saida;

        public SegundaFiadaComJanelasTests(ITestOutputHelper saida) => this.saida = saida;

        private static EixoDeParede Parede(string id, double x0, double y0, double x1, double y1, params AberturaNaParede[] aberturas)
            => new EixoDeParede(id, new Vetor2(x0, y0), new Vetor2(x1, y1), 14, ordem: long.Parse(id)).ComAberturas(aberturas);

        private static EixoDeParede[] Par4() => new[]
        {
            Parede("1516917", 462, 1052, 982, 1052,
                   new AberturaNaParede("1517179", TipoDeAbertura.Janela, 52, 173, 100, 221),
                   new AberturaNaParede("1517209", TipoDeAbertura.Janela, 347, 468, 100, 221)),
            Parede("1516687", 462, 840, 462, 1114),   // Grupo 4, ponta do início
            Parede("1517422", 982, 840, 982, 1114),   // cópia do Grupo 4, ponta do fim
            Parede("1517051", 722, 602, 722, 1052),   // Grupo 6, T no meio
        };

        [Fact]
        public void Par4_SegundaComJanelas_NaoTemJuntaAPrumoComAPrimeira()
        {
            var eixos = Par4();
            var processadas = eixos.Select(e => e.Id).ToHashSet();

            var semAberturas = ConfiguracaoPrimeiraFiada.Fabrica();
            semAberturas.Aberturas.ConsiderarNaModulacao = false;
            var primeira = PlanejadorComPrevisao.Planejar(eixos, semAberturas, processadas);
            var blocos = primeira.Linhas
                .SelectMany(linha => linha.PrimeiraFiada.Pecas.Select(peca => BlocoExistente.DaPeca(linha.PrimeiraFiada, peca)))
                .ToList();

            var comAberturas = ConfiguracaoPrimeiraFiada.Fabrica();
            comAberturas.Aberturas.ConsiderarNaModulacao = true;
            comAberturas.Aberturas.CompensadoresSobJanelas = true;
            var segunda = PlanejadorDaSegundaFiada.Planejar(eixos, comAberturas, processadas, blocos);

            foreach (var linha in segunda.Linhas)
            {
                var juntas = linha.SegundaFiada.Juntas();
                var aPrumo = juntas.Where(j => linha.JuntasDaPrimeira.Any(b => Math.Abs(b - j) < 3)).ToList();
                saida.WriteLine($"{string.Join("+", linha.Linha.Paredes)}: 1ª [{string.Join(" ", linha.JuntasDaPrimeira.Select(j => j.ToString("0.#")))}]");
                saida.WriteLine($"   2ª [{string.Join(" ", juntas.Select(j => j.ToString("0.#")))}] a prumo: {aPrumo.Count} · {string.Join("; ", linha.MotivosDeAmarracao)}");
                Assert.True(aPrumo.Count == 0, $"{string.Join("+", linha.Linha.Paredes)}: juntas a prumo em {string.Join(", ", aPrumo.Select(j => j.ToString("0.#")))}");
            }
        }

        /// <summary>A 1ª fiada como está no modelo (leitura de parede da PAR4, blocos com centro, direção e medidas).</summary>
        private static List<BlocoExistente> PrimeiraDoModelo() => new()
        {
            new(new Vetor2(462, 1007), new Vetor2(0, 1), 34, 14),
            new(new Vetor2(462, 1042), new Vetor2(0, 1), 4, 14),
            new(new Vetor2(462, 1077), new Vetor2(0, 1), 34, 14),
            new(new Vetor2(472, 1052), new Vetor2(1, 0), 34, 14),
            new(new Vetor2(509.5, 1052), new Vetor2(1, 0), 39, 14),
            new(new Vetor2(549.5, 1052), new Vetor2(1, 0), 39, 14),
            new(new Vetor2(589.5, 1052), new Vetor2(1, 0), 39, 14),
            new(new Vetor2(627, 1052), new Vetor2(1, 0), 34, 14),
            new(new Vetor2(662, 1052), new Vetor2(1, 0), 34, 14),
            new(new Vetor2(697, 1052), new Vetor2(1, 0), 34, 14),
            new(new Vetor2(749.5, 1052), new Vetor2(1, 0), 39, 14),
            new(new Vetor2(789.5, 1052), new Vetor2(1, 0), 39, 14),
            new(new Vetor2(829.5, 1052), new Vetor2(1, 0), 39, 14),
            new(new Vetor2(869.5, 1052), new Vetor2(1, 0), 39, 14),
            new(new Vetor2(909.5, 1052), new Vetor2(1, 0), 39, 14),
            new(new Vetor2(932, 1052), new Vetor2(1, 0), 4, 14),
            new(new Vetor2(954.5, 1052), new Vetor2(1, 0), 39, 14),
            new(new Vetor2(982, 1007), new Vetor2(0, 1), 34, 14),
            new(new Vetor2(982, 1042), new Vetor2(0, 1), 4, 14),
            new(new Vetor2(982, 1077), new Vetor2(0, 1), 34, 14),
        };

        [Theory]
        [InlineData(true, true)]
        [InlineData(true, false)]
        [InlineData(false, false)]
        public void Par4_PrimeiraDoModelo_SegundaComJanelas_NaoTemJuntaAPrumo(bool compensadoresSobJanelas, bool sem34)
        {
            var eixos = Par4();
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            configuracao.Aberturas.ConsiderarNaModulacao = true;
            configuracao.Aberturas.CompensadoresSobJanelas = compensadoresSobJanelas;
            if (sem34)
            {
                var pecas = configuracao.Linhas["14x39"].Pecas;
                pecas[34] = pecas[34] with { UsarEntreOsNos = false, UsarNasPontasSoltas = false };
            }

            var segunda = PlanejadorDaSegundaFiada.Planejar(eixos, configuracao, new HashSet<string> { "1516917" }, PrimeiraDoModelo());

            var linha = segunda.Linhas.Single(l => l.Linha.Paredes.Contains("1516917"));
            var juntas = linha.SegundaFiada.Juntas();
            var aPrumo = juntas.Where(j => linha.JuntasDaPrimeira.Any(b => Math.Abs(b - j) < 3)).ToList();
            saida.WriteLine($"1ª [{string.Join(" ", linha.JuntasDaPrimeira.Select(j => j.ToString("0.#")))}]");
            saida.WriteLine($"2ª [{string.Join(" ", juntas.Select(j => j.ToString("0.#")))}]");
            saida.WriteLine($"peças da 2ª: {string.Join(" ", linha.SegundaFiada.Pecas.Select(p => p.Peca.ComprimentoCm))} · {string.Join("; ", linha.MotivosDeAmarracao)}");
            Assert.True(aPrumo.Count == 0, $"juntas a prumo em {string.Join(", ", aPrumo.Select(j => j.ToString("0.#")))}");
        }
    }
}
