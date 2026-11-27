using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Core.PrimeiraFiada.Regras.Preferencias
{
    /// <summary>
    /// Soma o custo de cada peça do candidato pela tabela da linha (<see cref="LinhaDeBlocos.CustoDasPecas"/>),
    /// conforme o lugar dela no trecho. É a regra principal de preferência de peças: para mudar uma preferência,
    /// mude a tabela no arquivo da linha, não esta classe.
    /// </summary>
    public sealed class CustoDasPecasNoTrecho : IRegraDeModulacao
    {
        public string Id => "custo-das-pecas";
        public string Nome => "Custo das peças";
        public string Descricao => "Cada peça custa o valor da tabela da linha conforme o lugar: no trecho, na quina do L ou na ponta livre.";
        public TipoDeRegra Tipo => TipoDeRegra.Preferencia;
        public double PesoDeFabrica => 1;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            var tabela = candidato.Segmento.Linha.CustoDasPecas;
            var custoTotal = 0.0;
            var pecasCaras = new List<string>();

            for (var indice = 0; indice < candidato.Pecas.Count; indice++)
            {
                var peca = candidato.Pecas[indice];
                var lugar = LugarNoTrecho(candidato, indice);
                var custo = tabela.Da(peca.ComprimentoCm).No(lugar) ?? 0;

                custoTotal += custo;
                if (custo > 0)
                    pecasCaras.Add($"{peca.ComprimentoCm} {Descrever(lugar)}");
            }

            return ResultadoDeRegra.Custar(custoTotal, pecasCaras.Count > 0 ? string.Join(", ", pecasCaras) : null);
        }

        /// <summary>Lugar da peça no trecho: quina (ponta que passa no canto), ponta livre ou trecho comum.</summary>
        public static LugarDaPeca LugarNoTrecho(Candidato candidato, int indice)
        {
            var segmento = candidato.Segmento;
            var ehPrimeira = indice == 0;
            var ehUltima = indice == candidato.Pecas.Count - 1;

            if ((ehPrimeira && segmento.PontaInicio == TipoDePonta.Canto) || (ehUltima && segmento.PontaFim == TipoDePonta.Canto))
                return LugarDaPeca.NaQuina;

            if ((ehPrimeira && segmento.PontaInicio == TipoDePonta.Livre) || (ehUltima && segmento.PontaFim == TipoDePonta.Livre))
                return LugarDaPeca.NaPontaLivre;

            return LugarDaPeca.NoTrecho;
        }

        /// <summary>Peças do candidato que a tabela manda avisar ao usuário (ex.: 19 fora da ponta livre).</summary>
        public static IEnumerable<string> Avisos(Candidato candidato)
        {
            var tabela = candidato.Segmento.Linha.CustoDasPecas;

            for (var indice = 0; indice < candidato.Pecas.Count; indice++)
            {
                var peca = candidato.Pecas[indice];
                if (tabela.Da(peca.ComprimentoCm).AvisarNoTrecho && LugarNoTrecho(candidato, indice) == LugarDaPeca.NoTrecho)
                    yield return $"peça de {peca.ComprimentoCm} usada no trecho (fora da ponta livre): era a única forma de fechar";
            }
        }

        private static string Descrever(LugarDaPeca lugar) => lugar switch
        {
            LugarDaPeca.NaQuina => "na quina",
            LugarDaPeca.NaPontaLivre => "na ponta livre",
            _ => "no trecho",
        };
    }
}
