namespace JFSForge.Core.PrimeiraFiada.Linhas
{
    /// <summary>
    /// Uma peça de uma linha de blocos: comprimento nominal (sem junta), os papéis que ela cumpre
    /// e o nome do tipo de família usado como padrão de fábrica no catálogo.
    /// </summary>
    /// <remarks>
    /// Uma mesma peça pode ter vários papéis. Ex.: na linha 19, o bloco de 39 é inteiro e também peça de canto.
    /// </remarks>
    public sealed class PecaDaLinha
    {
        public int ComprimentoCm { get; }
        public IReadOnlyCollection<PapelPeca> Papeis { get; }
        public string TipoDeFabrica { get; }

        public PecaDaLinha(int comprimentoCm, string tipoDeFabrica, params PapelPeca[] papeis)
        {
            if (comprimentoCm <= 0)
                throw new ArgumentOutOfRangeException(nameof(comprimentoCm), "O comprimento da peça deve ser positivo.");

            if (string.IsNullOrWhiteSpace(tipoDeFabrica))
                throw new ArgumentException("Informe o nome do tipo de fábrica da peça.", nameof(tipoDeFabrica));

            if (papeis == null || papeis.Length == 0)
                throw new ArgumentException("A peça precisa ter pelo menos um papel.", nameof(papeis));

            ComprimentoCm = comprimentoCm;
            TipoDeFabrica = tipoDeFabrica;
            Papeis = papeis.Distinct().ToArray();
        }

        public bool Cumpre(PapelPeca papel) => Papeis.Contains(papel);

        public override string ToString() => $"{ComprimentoCm} ({string.Join(", ", Papeis)})";
    }
}
