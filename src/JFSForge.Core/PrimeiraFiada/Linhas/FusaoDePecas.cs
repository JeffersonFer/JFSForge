namespace JFSForge.Core.PrimeiraFiada.Linhas
{
    /// <summary>Duas peças que, encostadas (em qualquer ordem), viram a peça <see cref="Resultado"/> (D25).</summary>
    public sealed record FusaoDePecas(int ComprimentoA, int ComprimentoB, int Resultado)
    {
        public bool Junta(int primeiro, int segundo)
            => (primeiro == ComprimentoA && segundo == ComprimentoB) || (primeiro == ComprimentoB && segundo == ComprimentoA);
    }
}
