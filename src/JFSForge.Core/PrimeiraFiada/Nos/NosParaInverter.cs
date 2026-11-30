using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Geometria;

namespace JFSForge.Core.PrimeiraFiada.Nos
{
    /// <summary>Um nó a inverter, identificado pela posição e pelas paredes (o grafo é montado de novo a cada leitura).</summary>
    public sealed record NoAlvo(Vetor2 Posicao, IReadOnlyList<string> Paredes, TipoDeNo Tipo)
    {
        public static NoAlvo De(No no) => new(no.Posicao, ParedesOrdenadas(no).ToList(), no.Tipo);

        /// <summary>O nó do grafo é este alvo: mesmas paredes e na mesma posição (até o agrupamento de nós).</summary>
        public bool Corresponde(No no, Tolerancias tolerancias)
            => (no.Posicao - Posicao).Comprimento <= tolerancias.AgrupamentoDeNosCm
            && ParedesOrdenadas(no).SequenceEqual(Paredes);

        private static IEnumerable<string> ParedesOrdenadas(No no) => no.Paredes.OrderBy(id => id, StringComparer.Ordinal);
    }

    /// <summary>
    /// Edição de nós (D23): que nós inverter a partir de duas paredes escolhidas.
    /// Se as duas se encontram, os nós entre elas. Se não, os nós de cada uma com a(s) parede(s) que encontra(m) as duas
    /// (a "terceira" que liga as duas). Só nós em que alguém passa (L, T, cruz e oblíquos): continuação e ponta livre não
    /// têm amarração para inverter.
    /// </summary>
    public static class NosParaInverter
    {
        public static IReadOnlyList<No> Escolher(GrafoDeNos grafo, string paredeA, string paredeB)
            => Escolher(grafo.Nos.Where(TemAmarracao).ToList(), paredeA, paredeB);

        /// <summary>
        /// Várias paredes clicadas em sequência (D23): os nós de cada par seguido (como <see cref="Escolher(GrafoDeNos, string, string)"/>,
        /// na ordem dos cliques) e depois os nós em que outras paredes clicadas se encontram (ex.: a última fechando com a
        /// primeira). Cada nó entra uma vez só.
        /// </summary>
        public static IReadOnlyList<No> EscolherEmSequencia(GrafoDeNos grafo, IReadOnlyList<string> paredes)
        {
            var comAmarracao = grafo.Nos.Where(TemAmarracao).ToList();
            var escolhidos = new List<No>();
            var jaEscolhidos = new HashSet<int>();

            void Acrescentar(IEnumerable<No> nos)
            {
                foreach (var no in nos)
                    if (jaEscolhidos.Add(no.Id))
                        escolhidos.Add(no);
            }

            for (var indice = 0; indice + 1 < paredes.Count; indice++)
                Acrescentar(Escolher(comAmarracao, paredes[indice], paredes[indice + 1]));

            var clicadas = paredes.ToHashSet();
            Acrescentar(comAmarracao.Where(no => no.Paredes.Count(clicadas.Contains) >= 2));

            return escolhidos;
        }

        public static bool TemAmarracao(No no)
            => no.Tipo is not (TipoDeNo.PontaLivre or TipoDeNo.Continuacao or TipoDeNo.Irregular) && no.Paredes.Count() >= 2;

        private static IReadOnlyList<No> Escolher(List<No> comAmarracao, string paredeA, string paredeB)
        {
            var entreAsDuas = comAmarracao.Where(no => no.Paredes.Contains(paredeA) && no.Paredes.Contains(paredeB)).ToList();
            if (entreAsDuas.Count > 0)
                return entreAsDuas;

            // Aqui A e B não têm nó em comum, então nenhuma das duas aparece na interseção.
            HashSet<string> QueEncontram(string paredeId)
                => comAmarracao.Where(no => no.Paredes.Contains(paredeId)).SelectMany(no => no.Paredes).Where(id => id != paredeId).ToHashSet();

            var terceiras = QueEncontram(paredeA);
            terceiras.IntersectWith(QueEncontram(paredeB));

            return comAmarracao
                .Where(no => (no.Paredes.Contains(paredeA) || no.Paredes.Contains(paredeB)) && no.Paredes.Any(terceiras.Contains))
                .ToList();
        }
    }
}
