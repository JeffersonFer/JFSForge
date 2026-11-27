using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Core.PrimeiraFiada.Regras.Restricoes
{
    /// <summary>
    /// Peça marcada na tabela com <see cref="Linhas.CustoDaPeca.PodeEncostarNo54Perpendicular"/> = false (linha 14: o 9)
    /// nunca fica na ponta que para encostada, perpendicular, no 54 de um T ou de uma cruz.
    /// </summary>
    public sealed class NuncaEncostadaNo54 : IRegraDeModulacao
    {
        public string Id => "nunca-encostada-no-54";
        public string Nome => "Peça que nunca encosta no 54";
        public string Descricao => "Peça marcada (linha 14: o 9) nunca fica perpendicular ao 54 do T ou da cruz.";
        public TipoDeRegra Tipo => TipoDeRegra.Restricao;
        public double PesoDeFabrica => 1;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            var pecas = candidato.Pecas;
            var tabela = candidato.Segmento.Linha.CustoDasPecas;

            for (var indice = 0; indice < pecas.Count; indice++)
            {
                if (PosicaoNoTrecho.EncostadaPerpendicularNo54(candidato, indice) && !tabela.Da(pecas[indice]).PodeEncostarNo54Perpendicular)
                    return ResultadoDeRegra.Eliminar($"peça de {pecas[indice].ComprimentoCm} encostada no 54 do T/cruz");
            }

            return ResultadoDeRegra.Ok;
        }
    }
}
