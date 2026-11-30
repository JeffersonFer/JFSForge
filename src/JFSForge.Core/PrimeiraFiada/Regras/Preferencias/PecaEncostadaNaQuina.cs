using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Core.PrimeiraFiada.Regras.Preferencias
{
    /// <summary>
    /// Peça encostada numa quina de L paga <see cref="Linhas.CustoDaPeca.EncostadaNaQuina"/> da tabela
    /// (linha 14: o 9 = 250, "raríssimo"; o 4 é permitido). Encostar na quina = logo depois da peça da quina (parede que
    /// passa) ou na amarração do L (parede que para, perpendicular à quina).
    /// </summary>
    public sealed class PecaEncostadaNaQuina : IRegraDeModulacao
    {
        public string Id => "peca-encostada-na-quina";
        public string Nome => "Peça encostada na quina";
        public string Descricao => "Peça ao lado da quina do L, ou na ponta que para no L, custa o valor da coluna da tabela.";
        public TipoDeRegra Tipo => TipoDeRegra.Preferencia;
        public double PesoDeFabrica => 1;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            var tabela = candidato.Segmento.Linha.CustoDasPecas;
            var custo = 0.0;

            for (var indice = 0; indice < candidato.Pecas.Count; indice++)
                if (PosicaoNoTrecho.EncostadaNaQuina(candidato, indice) && !PosicaoNoTrecho.NaZonaPertoDoNo(candidato, indice))
                    custo += tabela.Da(candidato.Pecas[indice]).EncostadaNaQuina;

            return ResultadoDeRegra.Custar(custo, custo > 0 ? "peça encostada na quina" : null);
        }
    }
}
