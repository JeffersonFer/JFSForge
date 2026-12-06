namespace JFSForge.Core.PrimeiraFiada.Acompanhamento
{
    /// <summary>
    /// Um instantâneo do quantitativo de blocos do modelo inteiro num momento (janela "Acompanhar"):
    /// por linha ("14x39", "19x39") e comprimento de peça (cm), a quantidade de blocos daquele tipo.
    /// </summary>
    public sealed class ContagemDeBlocos
    {
        /// <summary>Quando o instantâneo foi tirado (hora local do usuário).</summary>
        public DateTime Momento { get; set; }

        /// <summary>Id da linha ("14x39") → comprimento da peça (cm) → quantidade de blocos.</summary>
        public Dictionary<string, Dictionary<int, int>> PorLinha { get; set; } = new();

        /// <summary>Área de parede, aço e graute do pavimento (nulo nos registros gravados antes das taxas).</summary>
        public AlvenariaDoRegistro? Alvenaria { get; set; }

        /// <summary>Soma de todos os blocos de uma linha (ou 0 se a linha não tem registro).</summary>
        public int TotalDaLinha(string linhaId)
            => PorLinha.TryGetValue(linhaId, out var porComprimento) ? porComprimento.Values.Sum() : 0;
    }
}
