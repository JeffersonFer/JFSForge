using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Core.PrimeiraFiada.Regras.Restricoes
{
    /// <summary>
    /// A peça de cada ponta precisa ser permitida naquele lugar pela tabela da linha (custo null = proibida):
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

            if (segmento.PontaInicio == TipoDePonta.Canto && pecas.Count == 0)
                return ResultadoDeRegra.Eliminar("o início passa no canto e não tem peça");
            if (segmento.PontaFim == TipoDePonta.Canto && pecas.Count == 0)
                return ResultadoDeRegra.Eliminar("o fim passa no canto e não tem peça");

            var tabela = segmento.Linha.CustoDasPecas;
            for (var indice = 0; indice < pecas.Count; indice++)
            {
                var lugar = Preferencias.CustoDasPecasNoTrecho.LugarNoTrecho(candidato, indice);
                if (!tabela.PermitidaNo(pecas[indice], lugar))
                    return ResultadoDeRegra.Eliminar($"peça de {pecas[indice].ComprimentoCm} proibida {(lugar == LugarDaPeca.NaQuina ? "na quina" : "na ponta livre")}");
            }

            return ResultadoDeRegra.Ok;
        }
    }

    /// <summary>
    /// Peça marcada na tabela com <see cref="CustoDaPeca.PodeEncostarNo54"/> = false (linha 14: o 9) nunca fica na ponta que
    /// para encostada, perpendicular, no 54 de um T ou de uma cruz.
    /// </summary>
    public sealed class NuncaEncostadaNo54 : IRegraDeModulacao
    {
        public string Id => "nunca-encostada-no-54";
        public string Nome => "Peça que nunca encosta no 54";
        public string Descricao => "O 9 nunca fica perpendicular ao 54 (ponta que para no T ou na cruz).";
        public TipoDeRegra Tipo => TipoDeRegra.Restricao;
        public double PesoDeFabrica => 1;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            var pecas = candidato.Pecas;
            var segmento = candidato.Segmento;
            var tabela = segmento.Linha.CustoDasPecas;

            if (pecas.Count == 0)
                return ResultadoDeRegra.Ok;

            if (segmento.PontaEncostaNo54(doInicio: true) && !tabela.Da(pecas[0].ComprimentoCm).PodeEncostarNo54)
                return ResultadoDeRegra.Eliminar($"peça de {pecas[0].ComprimentoCm} encostada no 54 (início)");

            if (segmento.PontaEncostaNo54(doInicio: false) && !tabela.Da(pecas[^1].ComprimentoCm).PodeEncostarNo54)
                return ResultadoDeRegra.Eliminar($"peça de {pecas[^1].ComprimentoCm} encostada no 54 (fim)");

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
