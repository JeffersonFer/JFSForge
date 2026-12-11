namespace JFSForge.Core.PrimeiraFiada.Nos
{
    /// <summary>
    /// Pedaço contínuo de uma parede no perímetro externo, ao longo do eixo dela (cm a partir do início do eixo), de nó
    /// a nó.
    /// </summary>
    /// <param name="NaPontaInicial">A faixa começa no primeiro nó da parede (a ponta dela, não um encontro no meio).</param>
    /// <param name="NaPontaFinal">A faixa termina no último nó da parede.</param>
    /// <param name="ParedesNasDivisas">
    /// Outras paredes dos nós em que a faixa termina no meio da parede (divisa entre o trecho externo e o interno): é
    /// nelas que a barra recortada dobra, como num encontro em L.
    /// </param>
    public sealed record FaixaExterna(double InicioCm, double FimCm, bool NaPontaInicial, bool NaPontaFinal, IReadOnlyList<string> ParedesNasDivisas)
    {
        /// <summary>A parede inteira está no perímetro.</summary>
        public bool ParedeInteira => NaPontaInicial && NaPontaFinal;
    }
}
