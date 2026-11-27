using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Core.PrimeiraFiada.Regras.Restricoes
{
    /// <summary>Juntas e folgas dentro do que a configuração "fora do módulo" permite.</summary>
    public sealed class MedidasDentroDosLimites : IRegraDeModulacao
    {
        public string Id => "medidas-dentro-dos-limites";
        public string Nome => "Juntas e folgas dentro dos limites";
        public string Descricao => "Folga só em ponta livre e até o máximo configurado; juntas variáveis dentro dos limites aceitos.";
        public TipoDeRegra Tipo => TipoDeRegra.Restricao;
        public double PesoDeFabrica => 1;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            var opcoes = contexto.Configuracao.ForaDoModulo;
            var tolerancia = contexto.Configuracao.Tolerancias.FechamentoCm;
            var segmento = candidato.Segmento;

            if (candidato.FolgaInicioCm > tolerancia && segmento.PontaInicio != TipoDePonta.Livre)
                return ResultadoDeRegra.Eliminar("folga no início, que não é ponta livre");

            if (candidato.FolgaFimCm > tolerancia && segmento.PontaFim != TipoDePonta.Livre)
                return ResultadoDeRegra.Eliminar("folga no fim, que não é ponta livre");

            if (candidato.FolgaTotalCm > opcoes.FolgaMaximaCm + tolerancia)
                return ResultadoDeRegra.Eliminar($"folga de {candidato.FolgaTotalCm:0.#} cm acima do máximo");

            var juntaRecusada = candidato.JuntasVariaveis().FirstOrDefault(junta => !opcoes.JuntaAceita(junta.LarguraCm));
            if (juntaRecusada != default)
                return ResultadoDeRegra.Eliminar($"junta de {juntaRecusada.LarguraCm:0.##} cm, fora dos limites aceitos");

            return ResultadoDeRegra.Ok;
        }
    }

    /// <summary>As peças não podem passar do espaço disponível.</summary>
    public sealed class NaoPassarDoComprimento : IRegraDeModulacao
    {
        public string Id => "nao-passar-do-comprimento";
        public string Nome => "Não passar do comprimento";
        public string Descricao => "Peças, juntas e folgas somadas não podem exceder o comprimento do segmento.";
        public TipoDeRegra Tipo => TipoDeRegra.Restricao;
        public double PesoDeFabrica => 1;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            var excesso = candidato.ComprimentoOcupadoCm - candidato.Segmento.ComprimentoCm;

            return excesso > contexto.Configuracao.Tolerancias.FechamentoCm
                ? ResultadoDeRegra.Eliminar($"passa {excesso:0.##} cm do comprimento")
                : ResultadoDeRegra.Ok;
        }
    }
}
