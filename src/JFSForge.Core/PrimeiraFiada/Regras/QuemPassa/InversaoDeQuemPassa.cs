using JFSForge.Core.PrimeiraFiada.Nos;

namespace JFSForge.Core.PrimeiraFiada.Regras.QuemPassa
{
    /// <summary>Decisão de quem passa na 2ª fiada: sempre o inverso da 1ª em cada encontro (D13).</summary>
    public static class InversaoDeQuemPassa
    {
        /// <summary>
        /// No L passa a outra parede; no T troca cabeça por pé; na cruz passa o outro par.
        /// Nós em que ninguém passa (ponta livre, continuação, irregular) continuam sem ninguém.
        /// </summary>
        public static IReadOnlySet<string> NaSegundaFiada(No no, IReadOnlySet<string> quemPassaNaPrimeira)
        {
            if (quemPassaNaPrimeira.Count == 0)
                return new HashSet<string>();

            return new HashSet<string>(no.Paredes.Where(paredeId => !quemPassaNaPrimeira.Contains(paredeId)));
        }
    }
}
