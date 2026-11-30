using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Core.PrimeiraFiada.Regras.Preferencias
{
    /// <summary>
    /// Peça encostada, em linha, num 54 (o fixo do T/cruz ou um 54 do próprio trecho) paga
    /// <see cref="Linhas.CustoDaPeca.AoLadoDo54"/> da tabela por 54 vizinho (linha 14: 4 e 9 = 200, "evitar ao máximo").
    /// Peça que some no recorte (dentro de porta) não paga.
    /// </summary>
    public sealed class PecaAoLadoDo54 : IRegraDeModulacao
    {
        public string Id => "peca-ao-lado-do-54";
        public string Nome => "Peça ao lado do 54";
        public string Descricao => "Peça marcada na tabela (4 e 9) encostada num 54 custa pontos.";
        public TipoDeRegra Tipo => TipoDeRegra.Preferencia;
        public double PesoDeFabrica => 1;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            var tabela = candidato.Segmento.Linha.CustoDasPecas;
            var custo = 0.0;

            for (var indice = 0; indice < candidato.Pecas.Count; indice++)
            {
                var custoAoLado = tabela.Da(candidato.Pecas[indice]).AoLadoDo54;
                if (custoAoLado > 0 && !PosicaoNoTrecho.SomeNoRecorte(candidato, indice))
                    custo += custoAoLado * PosicaoNoTrecho.QuantidadeDe54AoLado(candidato, indice);
            }

            return ResultadoDeRegra.Custar(custo, custo > 0 ? "compensador ao lado do 54" : null);
        }
    }
}
