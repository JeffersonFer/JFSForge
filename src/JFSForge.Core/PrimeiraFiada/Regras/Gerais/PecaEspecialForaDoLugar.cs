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
            var n = 0;

            for (var i = 0; i < pecas.Count; i++)
            {
                var p = pecas[i];
                if (p.Cumpre(PapelPeca.Inteiro))
                    continue;

                if (p.Cumpre(PapelPeca.T))
                {
                    n++;
                    continue;
                }

                if (p.Cumpre(PapelPeca.Canto))
                {
                    var naQuinaDoInicio = i == 0 && segmento.PontaInicio == TipoDePonta.Canto;
                    var naQuinaDoFim = i == pecas.Count - 1 && segmento.PontaFim == TipoDePonta.Canto;

                    if (!naQuinaDoInicio && !naQuinaDoFim)
                        n++;
                }
            }

            return ResultadoDeRegra.Custar(n, n > 0 ? $"{n} peça(s) de canto/T fora do lugar" : null);
        }
    }
}
