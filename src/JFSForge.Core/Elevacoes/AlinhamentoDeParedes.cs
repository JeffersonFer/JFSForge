using JFSForge.Core.PrimeiraFiada.Geometria;

namespace JFSForge.Core.Elevacoes
{
    /// <summary>
    /// Decide se uma parede pode entrar na mesma elevação da referência: paralela a ela e com o eixo na mesma reta (com
    /// folga, para paredes de espessuras diferentes alinhadas por uma face). Tudo em planta, em centímetros.
    /// </summary>
    public static class AlinhamentoDeParedes
    {
        /// <summary>Desvio de ângulo aceito entre os eixos.</summary>
        public const double ToleranciaDeAnguloGraus = 1.0;

        /// <summary>Distância aceita do eixo da parede à reta do eixo da referência (cobre 14 × 19 alinhadas pela face).</summary>
        public const double ToleranciaDeAfastamentoCm = 10.0;

        /// <summary>Por que a parede não está alinhada com a referência; null se está.</summary>
        public static string? Motivo(Vetor2 inicioDaReferencia, Vetor2 fimDaReferencia, Vetor2 inicio, Vetor2 fim)
        {
            var direcaoDaReferencia = fimDaReferencia - inicioDaReferencia;
            var direcao = fim - inicio;
            if (direcaoDaReferencia.Comprimento < 1e-6 || direcao.Comprimento < 1e-6)
                return "parede sem comprimento";

            var angulo = Vetor2.AnguloEntreGraus(direcaoDaReferencia, direcao);
            if (Math.Min(angulo, 180 - angulo) > ToleranciaDeAnguloGraus)
                return "não é paralela à referência";

            var normal = direcaoDaReferencia.Unitario.Perpendicular;
            var afastamento = Math.Max(
                Math.Abs((inicio - inicioDaReferencia).Ponto(normal)),
                Math.Abs((fim - inicioDaReferencia).Ponto(normal)));
            return afastamento > ToleranciaDeAfastamentoCm
                ? $"eixo a {afastamento:0.#} cm da reta da referência"
                : null;
        }

        /// <summary>
        /// Trecho que as paredes ocupam ao longo da reta da referência, em cm a partir do início dela (pode ser negativo).
        /// O meio desse trecho é onde fica o marcador da elevação do conjunto.
        /// </summary>
        public static (double Inicio, double Fim) TrechoAoLongoDaReferencia(
            Vetor2 inicioDaReferencia, Vetor2 fimDaReferencia, IEnumerable<(Vetor2 Inicio, Vetor2 Fim)> paredes)
        {
            var direcao = (fimDaReferencia - inicioDaReferencia).Unitario;
            var posicoes = paredes
                .SelectMany(parede => new[] { parede.Inicio, parede.Fim })
                .Append(inicioDaReferencia).Append(fimDaReferencia)
                .Select(ponto => (ponto - inicioDaReferencia).Ponto(direcao))
                .ToList();
            return (posicoes.Min(), posicoes.Max());
        }
    }
}
