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

        private static EixoDeParede Parede(string id, double xInicio, double yInicio, double xFim, double yFim, params AberturaNaParede[] aberturas)
            => new EixoDeParede(id, new Vetor2(xInicio, yInicio), new Vetor2(xFim, yFim), 14, ordem: long.Parse(id)).ComAberturas(aberturas);

        private static AberturaNaParede Porta(string id, double inicioCm, double fimCm, double topoCm)
            => new(id, TipoDeAbertura.Porta, inicioCm, fimCm, 0, topoCm);

        private static AberturaNaParede Janela(string id, double inicioCm, double fimCm, double baseCm, double topoCm)
            => new(id, TipoDeAbertura.Janela, inicioCm, fimCm, baseCm, topoCm);
    }
}
