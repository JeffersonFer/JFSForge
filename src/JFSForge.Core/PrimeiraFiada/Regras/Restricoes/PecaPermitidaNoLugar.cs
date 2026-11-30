using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Core.PrimeiraFiada.Regras.Restricoes
{
    /// <summary>
    /// Cada peça precisa ser permitida no lugar em que está, pela tabela da linha (custo null = proibida):
    /// na quina do L (linha 14: 34, 39 ou 54) e na ponta livre (linha 14: 4 e 9 nunca).
    /// </summary>
    public sealed class PecaPermitidaNoLugar : IRegraDeModulacao
    {
        public string Id => "peca-permitida-no-lugar";
        public string Nome => "Peça permitida no lugar";
        public string Descricao => "A peça da quina e a da ponta livre devem ser permitidas nesses lugares pela tabela da linha.";
        public TipoDeRegra Tipo => TipoDeRegra.Restricao;
        public double PesoDeFabrica => 1;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            var pecas = candidato.Pecas;
            var segmento = candidato.Segmento;

            if (pecas.Count == 0 && (segmento.PontaInicio == TipoDePonta.Canto || segmento.PontaFim == TipoDePonta.Canto))
                return ResultadoDeRegra.Eliminar("a parede passa no canto e o trecho não tem peça para a quina");

            for (var indice = 0; indice < pecas.Count; indice++)
            {
                // Só quina e ponta livre eliminam; batente fora da regra é custo (PecaNoBatente), para nunca deixar trecho vazio.
                var lugar = PosicaoNoTrecho.Lugar(candidato, indice);
                if (lugar is not (LugarDaPeca.NaQuina or LugarDaPeca.NaPontaLivre))
                    continue;

                if (!segmento.Linha.CustoDasPecas.PermitidaNo(pecas[indice], lugar))
                    return ResultadoDeRegra.Eliminar($"peça de {pecas[indice].ComprimentoCm} proibida {(lugar == LugarDaPeca.NaQuina ? "na quina" : "na ponta livre")}");
            }

            return ResultadoDeRegra.Ok;
        }
    }
}
