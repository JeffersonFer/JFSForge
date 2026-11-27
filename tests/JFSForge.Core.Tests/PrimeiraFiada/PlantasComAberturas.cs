using JFSForge.Core.PrimeiraFiada.Aberturas;
using JFSForge.Core.PrimeiraFiada.Geometria;
using JFSForge.Core.PrimeiraFiada.Nos;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>
    /// Plantas com portas e janelas tiradas dos relatórios do usuário no Revit (D17), para as etapas B a F das aberturas.
    /// Coordenadas e batentes copiados do relatório da 1ª fiada (eixo do núcleo, cm).
    /// </summary>
    internal static class PlantasComAberturas
    {
        /// <summary>
        /// 1ª planta com aberturas (paredes aleatórias): 8 paredes de 14, três portas que cortam as fiadas 1 e 2
        /// e duas janelas (peitoris 100 e 160) que não cortam.
        /// </summary>
        public static EixoDeParede[] Aleatoria() => new[]
        {
            Parede("1135726", 1107.96, 770.24, 1547.96, 770.24),
            Parede("1135785", 1547.96, 770.24, 1547.96, 504.24,
                   Janela("1151879", 105, 226, 100, 221)),
            Parede("1135881", 1547.96, 504.24, 1107.96, 504.24,
                   Porta("1151719", 195, 286, 221)),
            Parede("1135921", 1107.96, 504.24, 1107.96, 770.24,
                   Janela("1151969", 38, 99, 160, 221)),
            Parede("1136042", 1363.96, 770.24, 1363.96, 680.24),
            Parede("1136109", 1363.96, 680.24, 1547.96, 680.24),
            Parede("1136231", 1220.96, 504.24, 1220.96, 844.24,
                   Porta("1151925", 109.5, 230.5, 221)),
            Parede("1136301", 1220.96, 844.24, 1412.96, 844.24,
                   Porta("1152573", 39, 160, 221)),
        };

        /// <summary>
        /// 2ª planta com aberturas (paredes modulares): 12 paredes de 14 e 2 vizinhas soltas. Casos: porta a 12 cm do início
        /// da parede, que nasce num T (sobram ~5 cm entre a face da outra parede e o batente); janela até o chão (base 0,
        /// corta as duas fiadas como porta); parede longa com janela, janela alta e porta.
        /// </summary>
        public static EixoDeParede[] Modular() => new[]
        {
            Parede("1136436", 1715.96, 770.24, 2165.96, 770.24,
                   Porta("1149996", 302, 423, 221)),
            Parede("1136437", 2165.96, 770.24, 2165.96, 393.24),
            Parede("1136438", 2165.96, 525.24, 1715.96, 525.24,
                   Porta("1149855", 12, 103, 221)),
            Parede("1136439", 1715.96, 525.24, 1715.96, 770.24,
                   Janela("1150139", 102, 223, 100, 221)),
            Parede("1136440", 1940.96, 770.24, 1940.96, 680.24),
            Parede("1136441", 1940.96, 680.24, 2165.96, 680.24),
            Parede("1136442", 1830.96, 525.24, 1830.96, 870.24),
            Parede("1136443", 1830.96, 870.24, 1997.96, 870.24),
            Parede("1139748", 2592.96, 420.24, 1823.96, 420.24,
                   Janela("1152186", 104, 305, 0, 121),
                   Janela("1150334", 469, 530, 160, 221),
                   Porta("1151429", 590, 681, 221)),
            Parede("1140180", 2245.96, 420.24, 2245.96, 505.24),
            Parede("1140241", 2245.96, 505.24, 2365.96, 505.24,
                   Janela("1152026", 32, 93, 160, 221)),
            Parede("1140354", 2365.96, 505.24, 2365.96, 642.24),
            // Vizinhas (entram nos encontros, não recebem blocos).
            Parede("1146248", 1487.53, 305.96, 1617.53, 305.96),
            Parede("1146353", 1617.53, 305.96, 1617.53, 235.96),
        };

        /// <summary>Ids das paredes processadas na planta modular (as outras duas são vizinhas).</summary>
        public static IReadOnlySet<string> ProcessadasDaModular()
            => Modular().Select(parede => parede.Id).Where(id => id is not ("1146248" or "1146353")).ToHashSet();

        private static EixoDeParede Parede(string id, double xInicio, double yInicio, double xFim, double yFim, params AberturaNaParede[] aberturas)
            => new EixoDeParede(id, new Vetor2(xInicio, yInicio), new Vetor2(xFim, yFim), 14, ordem: long.Parse(id)).ComAberturas(aberturas);

        private static AberturaNaParede Porta(string id, double inicioCm, double fimCm, double topoCm)
            => new(id, TipoDeAbertura.Porta, inicioCm, fimCm, 0, topoCm);

        private static AberturaNaParede Janela(string id, double inicioCm, double fimCm, double baseCm, double topoCm)
            => new(id, TipoDeAbertura.Janela, inicioCm, fimCm, baseCm, topoCm);
    }
}
