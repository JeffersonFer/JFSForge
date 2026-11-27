using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Core.PrimeiraFiada.Regras.Gerais
{
    /// <summary>Regra 3 — juntas e folgas dentro do que a configuração "fora do módulo" permite.</summary>
    public sealed class MedidasDentroDosLimites : IRegraDeModulacao
    {
        public string Id => "medidas-dentro-dos-limites";
        public string Nome => "Juntas e folgas dentro dos limites";
        public string Descricao => "Folga só em ponta livre e até o máximo configurado; acréscimo nas juntas até o máximo configurado.";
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

            if (candidato.AcrescimoPorJuntaCm > opcoes.AcrescimoMaximoPorJuntaCm + 1e-9)
                return ResultadoDeRegra.Eliminar($"juntas com {candidato.AcrescimoPorJuntaCm:0.##} cm a mais, acima do máximo");

            return ResultadoDeRegra.Ok;
        }
    }

    /// <summary>Regra 4 — as peças não podem passar do espaço disponível.</summary>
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

    /// <summary>Regra 11 — prefere fechar exatamente; folga e acréscimo nas juntas custam por centímetro.</summary>
    public sealed class FolgaMinima : IRegraDeModulacao
    {
        public string Id => "folga-minima";
        public string Nome => "Folga mínima";
        public string Descricao => "Cada centímetro de folga na ponta ou de acréscimo nas juntas custa pontos.";
        public TipoDeRegra Tipo => TipoDeRegra.Preferencia;
        public double PesoDeFabrica => 4;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            var juntas = Math.Max(0, candidato.Quantidade - 1);
            var total = candidato.FolgaTotalCm + candidato.AcrescimoPorJuntaCm * juntas;

            return ResultadoDeRegra.Custar(total, total > 0 ? $"{total:0.#} cm de folga/acréscimo" : null);
        }
    }
}
