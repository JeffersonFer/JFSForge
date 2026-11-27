using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Core.PrimeiraFiada.Regras.Restricoes
{
    /// <summary>
    /// Na ponta em que a parede passa no canto, a peça da quina precisa ser uma que a tabela da linha aceita na quina
    /// (linha 14: 34, 39 ou 54). Peças curtas não atravessam a outra parede.
    /// </summary>
    public sealed class PecaPermitidaNaQuina : IRegraDeModulacao
    {
        public string Id => "peca-permitida-na-quina";
        public string Nome => "Peça permitida na quina";
        public string Descricao => "Na ponta que passa no canto, a peça da quina deve ser uma das aceitas na quina pela tabela da linha.";
        public TipoDeRegra Tipo => TipoDeRegra.Restricao;
        public double PesoDeFabrica => 1;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            var pecas = candidato.Pecas;
            var segmento = candidato.Segmento;
            var tabela = segmento.Linha.CustoDasPecas;

            if (segmento.PontaInicio == TipoDePonta.Canto && (pecas.Count == 0 || !tabela.PodeSerQuina(pecas[0])))
                return ResultadoDeRegra.Eliminar("o início passa no canto e a primeira peça não pode ser quina");

            if (segmento.PontaFim == TipoDePonta.Canto && (pecas.Count == 0 || !tabela.PodeSerQuina(pecas[^1])))
                return ResultadoDeRegra.Eliminar("o fim passa no canto e a última peça não pode ser quina");

            return ResultadoDeRegra.Ok;
        }
    }

    /// <summary>
    /// Compensadores (linha 14: 4 e 9) nunca lado a lado — combinado com o usuário. Antes era preferência (custo 20);
    /// virou restrição porque dois compensadores juntos nunca são aceitáveis.
    /// </summary>
    public sealed class CompensadoresSeparados : IRegraDeModulacao
    {
        public string Id => "compensadores-separados";
        public string Nome => "Compensadores nunca vizinhos";
        public string Descricao => "Dois compensadores (4 ou 9) lado a lado eliminam o candidato.";
        public TipoDeRegra Tipo => TipoDeRegra.Restricao;
        public double PesoDeFabrica => 1;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            for (var indice = 1; indice < candidato.Pecas.Count; indice++)
                if (candidato.Pecas[indice].Cumpre(PapelPeca.Compensador) && candidato.Pecas[indice - 1].Cumpre(PapelPeca.Compensador))
                    return ResultadoDeRegra.Eliminar($"compensadores vizinhos ({candidato.Pecas[indice - 1].ComprimentoCm} e {candidato.Pecas[indice].ComprimentoCm})");

            return ResultadoDeRegra.Ok;
        }
    }

    /// <summary>Juntas e folgas dentro do que a configuração "fora do módulo" permite.</summary>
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
