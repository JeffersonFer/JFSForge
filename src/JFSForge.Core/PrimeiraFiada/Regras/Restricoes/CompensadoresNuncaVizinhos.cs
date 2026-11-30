using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Core.PrimeiraFiada.Regras.Restricoes
{
    /// <summary>
    /// Compensadores (peças com papel <see cref="PapelPeca.Compensador"/>; linha 14: 4 e 9) nunca lado a lado, em lugar
    /// nenhum — nem dentro do vão nem no espaço de um vão colado no nó (D24: a exceção das aberturas causava problemas).
    /// Precisando de dois ou mais, eles alternam com blocos entre eles.
    /// </summary>
    public sealed class CompensadoresNuncaVizinhos : IRegraDeModulacao
    {
        public string Id => "compensadores-separados";
        public string Nome => "Compensadores nunca vizinhos";
        public string Descricao => "Dois compensadores (4 ou 9) lado a lado eliminam o candidato, também nas aberturas: entre dois compensadores sempre há um bloco.";
        public TipoDeRegra Tipo => TipoDeRegra.Restricao;
        public double PesoDeFabrica => 1;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            var pecas = candidato.Pecas;

            for (var indice = 1; indice < pecas.Count; indice++)
                if (pecas[indice].Cumpre(PapelPeca.Compensador) && pecas[indice - 1].Cumpre(PapelPeca.Compensador))
                    return ResultadoDeRegra.Eliminar($"compensadores vizinhos ({pecas[indice - 1].ComprimentoCm} e {pecas[indice].ComprimentoCm})");

            return ResultadoDeRegra.Ok;
        }
    }
}
