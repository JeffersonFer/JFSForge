namespace JFSForge.Core.PrimeiraFiada.Nos
{
    /// <summary>Resultado da montagem: nós classificados e trechos de cada parede (D8).</summary>
    public sealed class GrafoDeNos
    {
        public IReadOnlyList<No> Nos { get; }
        public IReadOnlyList<TrechoDeParede> Trechos { get; }

        /// <summary>Situações que o usuário deve conferir (nós irregulares, paredes sobrepostas...).</summary>
        public IReadOnlyList<string> Avisos { get; }

        public GrafoDeNos(IReadOnlyList<No> nos, IReadOnlyList<TrechoDeParede> trechos, IReadOnlyList<string> avisos)
        {
            Nos = nos;
            Trechos = trechos;
            Avisos = avisos;
        }

        /// <summary>Trechos de uma parede, na ordem do eixo (do início para o fim).</summary>
        public IReadOnlyList<TrechoDeParede> TrechosDaParede(string paredeId)
            => Trechos.Where(t => t.ParedeId == paredeId).OrderBy(t => t.InicioCm).ToList();

        /// <summary>Nós de que a parede participa, na ordem do eixo.</summary>
        public IReadOnlyList<No> NosDaParede(string paredeId)
            => Nos.Where(n => n.Bracos.Any(b => b.ParedeId == paredeId))
                  .OrderBy(n => n.Bracos.First(b => b.ParedeId == paredeId).PosicaoNaParedeCm)
                  .ToList();
    }
}
