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
            => Trechos.Where(trecho => trecho.ParedeId == paredeId).OrderBy(trecho => trecho.InicioCm).ToList();

        /// <summary>Nós de que a parede participa, na ordem do eixo.</summary>
        public IReadOnlyList<No> NosDaParede(string paredeId)
            => Nos.Where(no => no.Bracos.Any(braco => braco.ParedeId == paredeId))
                  .OrderBy(no => no.Bracos.First(braco => braco.ParedeId == paredeId).PosicaoNaParedeCm)
                  .ToList();
    }
}
