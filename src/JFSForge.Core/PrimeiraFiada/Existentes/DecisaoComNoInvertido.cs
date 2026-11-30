using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Nos;
using JFSForge.Core.PrimeiraFiada.Regras.QuemPassa;

namespace JFSForge.Core.PrimeiraFiada.Existentes
{
    /// <summary>
    /// Edição de nós (D23): quem passa em cada nó ao refazer as paredes de um nó com a amarração invertida.
    /// O nó alvo fica com o inverso do que está no modelo (no L passa a outra; no T troca cabeça por pé, e o 54 muda de
    /// parede; na cruz passa o outro par). Os demais nós ficam como estão no modelo, para só o alvo mudar.
    /// </summary>
    /// <remarks>
    /// "Como está no modelo" = <see cref="DecisaoPorBlocosExistentes.QuemPassa"/> olhando os blocos de todas as paredes do
    /// nó (nenhuma tratada como processada). Nó sem blocos: o alvo inverte a regra; os outros ficam livres (regra/otimização).
    /// </remarks>
    public static class DecisaoComNoInvertido
    {
        private static readonly IReadOnlySet<string> NenhumaProcessada = new HashSet<string>();

        public static Func<No, IReadOnlySet<string>?> Criar(
            NoAlvo alvo,
            IReadOnlyDictionary<string, EixoDeParede> paredes,
            IReadOnlyList<BlocoExistente> blocosDaPrimeiraFiada,
            ConfiguracaoPrimeiraFiada configuracao)
        {
            return no =>
            {
                var comoEsta = ComoEsta(no, paredes, blocosDaPrimeiraFiada, configuracao.Tolerancias);
                if (!alvo.Corresponde(no, configuracao.Tolerancias))
                    return comoEsta;

                return InversaoDeQuemPassa.NaSegundaFiada(no, comoEsta ?? DecisaoDeQuemPassa.PorRegra(no, paredes, configuracao.QuemPassa));
            };
        }

        /// <summary>Quem passa hoje no nó, pelos blocos do modelo (null se ninguém tem bloco ali). Para o relatório.</summary>
        public static IReadOnlySet<string>? ComoEsta(No no, IReadOnlyDictionary<string, EixoDeParede> paredes,
                                                     IReadOnlyList<BlocoExistente> blocosDaPrimeiraFiada, Tolerancias tolerancias)
            => DecisaoPorBlocosExistentes.QuemPassa(no, paredes, blocosDaPrimeiraFiada, NenhumaProcessada, tolerancias);
    }
}
