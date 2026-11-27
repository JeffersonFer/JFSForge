using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Core.PrimeiraFiada.Regras.Gerais
{
    /// <summary>
    /// Regra 15 — peça de canto só na ponta que passa no canto; peça de T só onde o montador a fixou (no pé do T).
    /// Evita que essas peças sejam usadas como "enchimento" num trecho reto para fugir de um compensador.
    /// </summary>
    /// <remarks>
    /// Peças que também são inteiras (ex.: o 39 da linha 19, que é inteiro e canto) não contam.
    /// </remarks>
    public sealed class PecaEspecialForaDoLugar : IRegraDeModulacao
    {
        public string Id => "peca-especial-fora-do-lugar";
        public string Nome => "Peça de canto ou de T fora do lugar";
        public string Descricao => "Peça de canto fora da ponta que passa, ou peça de T usada como enchimento, custa pontos.";
        public TipoDeRegra Tipo => TipoDeRegra.Preferencia;
        public double PesoDeFabrica => 30;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            var pecas = candidato.Pecas;
            var segmento = candidato.Segmento;
            var quantidade = 0;

            for (var indice = 0; indice < pecas.Count; indice++)
            {
                var peca = pecas[indice];
                if (peca.Cumpre(PapelPeca.Inteiro))
                    continue;

                if (peca.Cumpre(PapelPeca.T))
                {
                    quantidade++;
                    continue;
                }

                if (peca.Cumpre(PapelPeca.Canto))
                {
                    var naQuinaDoInicio = indice == 0 && segmento.PontaInicio == TipoDePonta.Canto;
                    var naQuinaDoFim = indice == pecas.Count - 1 && segmento.PontaFim == TipoDePonta.Canto;

                    if (!naQuinaDoInicio && !naQuinaDoFim)
                        quantidade++;
                }
            }

            return ResultadoDeRegra.Custar(quantidade, quantidade > 0 ? $"{quantidade} peça(s) de canto/T fora do lugar" : null);
        }
    }
}
