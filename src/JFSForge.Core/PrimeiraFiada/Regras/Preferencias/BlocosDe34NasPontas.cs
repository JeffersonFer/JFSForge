using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Core.PrimeiraFiada.Regras.Preferencias
{
    /// <summary>
    /// Regra do usuário (10/12/2026): em trecho sem portas nem janelas, os blocos de 34 vão para as pontas do trecho
    /// (entre nós) e se dividem — 4 → 2 + 2, 3 → 2 + 1. Com uma ponta solta, ela fica com a metade maior (1 → na ponta
    /// solta, 3 → 2 na ponta solta). Preferência forte: cada 34 fora do lugar custa <see cref="CustoPorBloco"/>.
    /// </summary>
    public sealed class BlocosDe34NasPontas : IRegraDeModulacao
    {
        /// <summary>Custo de cada 34 no miolo ou do lado errado (acima das demais preferências de posição).</summary>
        public const double CustoPorBloco = 300;

        public string Id => "blocos-de-34-nas-pontas";
        public string Nome => "Blocos de 34 divididos nas pontas";
        public string Descricao => "Sem aberturas, os 34 vão para as pontas do trecho, divididos (4 → 2 + 2, 3 → 2 + 1); a ponta solta fica com a metade maior.";
        public TipoDeRegra Tipo => TipoDeRegra.Preferencia;
        public double PesoDeFabrica => 1;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            var segmento = candidato.Segmento;
            if (segmento.TemVaos)
                return ResultadoDeRegra.Ok;

            var indices = Enumerable.Range(0, candidato.Pecas.Count)
                .Where(indice => Math.Abs(candidato.Pecas[indice].ComprimentoCm - OrientacaoDasPecas.ComprimentoDoBlocoDe34Cm) < 0.01)
                .ToList();
            if (indices.Count == 0)
                return ResultadoDeRegra.Ok;

            var (grupoDoInicio, grupoDoFim) = candidato.GruposDePonta();
            if (grupoDoInicio == candidato.Pecas.Count)
                return ResultadoDeRegra.Ok;   // trecho sem inteiro: não há miolo nem lados

            var noInicio = indices.Count(indice => indice < grupoDoInicio);
            var noFim = indices.Count(indice => indice >= candidato.Pecas.Count - grupoDoFim);
            var noMiolo = indices.Count - noInicio - noFim;

            var total = indices.Count;
            var maior = (total + 1) / 2;
            var soltaNoInicio = segmento.PontaInicio == TipoDePonta.Livre;
            var soltaNoFim = segmento.PontaFim == TipoDePonta.Livre;

            int foraDoLado;
            if (soltaNoInicio != soltaNoFim)
            {
                // Uma ponta solta: ela fica com a metade maior; o que faltar ou sobrar nela é 34 do lado errado.
                var naSolta = soltaNoInicio ? noInicio : noFim;
                foraDoLado = Math.Abs(naSolta - maior);
            }
            else
            {
                // Divisão por igual (a diferença de 1 no ímpar pode ficar de qualquer lado).
                foraDoLado = Math.Max(0, Math.Abs(noInicio - noFim) - total % 2) / 2;
            }

            var custo = (noMiolo + foraDoLado) * CustoPorBloco;
            return ResultadoDeRegra.Custar(custo, custo > 0 ? $"34 fora da divisão nas pontas ({noInicio} + {noFim}{(noMiolo > 0 ? $", {noMiolo} no miolo" : "")})" : null);
        }
    }
}
