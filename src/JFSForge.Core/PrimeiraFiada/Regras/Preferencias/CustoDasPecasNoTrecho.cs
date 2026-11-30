using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Core.PrimeiraFiada.Regras.Preferencias
{
    /// <summary>
    /// A regra principal de preferência de peças: soma o custo de cada peça pela tabela da linha
    /// (<see cref="LinhaDeBlocos.CustoDasPecas"/>), conforme o lugar dela — no trecho, na quina do L ou na ponta livre.
    /// Para mudar uma preferência, mude a tabela no arquivo da linha, não esta classe.
    /// </summary>
    public sealed class CustoDasPecasNoTrecho : IRegraDeModulacao
    {
        public string Id => "custo-das-pecas";
        public string Nome => "Custo das peças";
        public string Descricao => "Cada peça custa o valor da tabela da linha conforme o lugar: no trecho, na quina do L, na ponta livre, no batente ou dentro do vão.";
        public TipoDeRegra Tipo => TipoDeRegra.Preferencia;
        public double PesoDeFabrica => 1;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            var tabela = candidato.Segmento.Linha.CustoDasPecas;
            var custoTotal = 0.0;
            var pecasComCusto = new List<string>();

            for (var indice = 0; indice < candidato.Pecas.Count; indice++)
            {
                var peca = candidato.Pecas[indice];
                var lugar = PosicaoNoTrecho.Lugar(candidato, indice);
                var custo = tabela.Da(peca).No(lugar) ?? 0;

                custoTotal += custo;
                if (custo > 0)
                    pecasComCusto.Add($"{peca.ComprimentoCm} {Descrever(lugar)}");
            }

            return ResultadoDeRegra.Custar(custoTotal, pecasComCusto.Count > 0 ? string.Join(", ", pecasComCusto) : null);
        }

        /// <summary>Peças do candidato que a tabela manda avisar ao usuário (ex.: 19 fora da ponta livre).</summary>
        public static IEnumerable<string> Avisos(Candidato candidato)
        {
            var tabela = candidato.Segmento.Linha.CustoDasPecas;

            for (var indice = 0; indice < candidato.Pecas.Count; indice++)
            {
                var peca = candidato.Pecas[indice];
                if (tabela.Da(peca).AvisarNoTrecho && PosicaoNoTrecho.Lugar(candidato, indice) == LugarDaPeca.NoTrecho)
                    yield return $"peça de {peca.ComprimentoCm} usada no trecho (fora da ponta livre): era a única forma de fechar";
            }
        }

        private static string Descrever(LugarDaPeca lugar) => lugar switch
        {
            LugarDaPeca.NaQuina => "na quina",
            LugarDaPeca.NaPontaLivre => "na ponta livre",
            LugarDaPeca.NoVao => "dentro do vão",
            LugarDaPeca.NoBatente => "no batente",
            _ => "no trecho",
        };
    }
}
