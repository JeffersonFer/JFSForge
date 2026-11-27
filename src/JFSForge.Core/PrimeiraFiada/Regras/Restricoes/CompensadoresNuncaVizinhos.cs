using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Core.PrimeiraFiada.Regras.Restricoes
{
    /// <summary>
    /// Compensadores (peças com papel <see cref="PapelPeca.Compensador"/>; linha 14: 4 e 9) nunca lado a lado.
    /// </summary>
    public sealed class CompensadoresNuncaVizinhos : IRegraDeModulacao
    {
        public string Id => "compensadores-separados";
        public string Nome => "Compensadores nunca vizinhos";
        public string Descricao => "Dois compensadores (4 ou 9) lado a lado eliminam o candidato.";
        public TipoDeRegra Tipo => TipoDeRegra.Restricao;
        public double PesoDeFabrica => 1;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            var pecas = candidato.Pecas;

            for (var indice = 1; indice < pecas.Count; indice++)
                if (pecas[indice].Cumpre(PapelPeca.Compensador) && pecas[indice - 1].Cumpre(PapelPeca.Compensador)
                    && !SomemOuFicamPertoDoNo(candidato, indice - 1, indice))
                    return ResultadoDeRegra.Eliminar($"compensadores vizinhos ({pecas[indice - 1].ComprimentoCm} e {pecas[indice].ComprimentoCm})");

            return ResultadoDeRegra.Ok;
        }

        /// <summary>
        /// Aberturas (D17): os dois compensadores somem no recorte (dentro de porta) ou estão no espaço de um vão colado no nó,
        /// onde combinações de compensadores são permitidas.
        /// </summary>
        private static bool SomemOuFicamPertoDoNo(Candidato candidato, int primeiro, int segundo)
            => (PosicaoNoTrecho.SomeNoRecorte(candidato, primeiro) && PosicaoNoTrecho.SomeNoRecorte(candidato, segundo))
            || (PosicaoNoTrecho.NaZonaPertoDoNo(candidato, primeiro) && PosicaoNoTrecho.NaZonaPertoDoNo(candidato, segundo));
    }
}
