using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Core.PrimeiraFiada.Regras.Gerais
{
    /// <summary>Regra 1 — no canto em que a parede passa, a peça da quina é a peça de canto da linha.</summary>
    public sealed class CantoNaPontaQuePassa : IRegraDeModulacao
    {
        public string Id => "canto-na-ponta-que-passa";
        public string Nome => "Peça de canto na ponta que passa";
        public string Descricao => "No canto em L em que a parede passa, a primeira peça a partir da quina deve ser a peça de canto da linha.";
        public TipoDeRegra Tipo => TipoDeRegra.Restricao;
        public double PesoDeFabrica => 1;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            var pecas = candidato.Pecas;
            var segmento = candidato.Segmento;

            if (segmento.PontaInicio == TipoDePonta.Canto && (pecas.Count == 0 || !pecas[0].Cumpre(PapelPeca.Canto)))
                return ResultadoDeRegra.Eliminar("o início passa no canto e não começa com a peça de canto");

            if (segmento.PontaFim == TipoDePonta.Canto && (pecas.Count == 0 || !pecas[^1].Cumpre(PapelPeca.Canto)))
                return ResultadoDeRegra.Eliminar("o fim passa no canto e não termina com a peça de canto");

            return ResultadoDeRegra.Ok;
        }
    }

    /// <summary>Regra 9 — compensador colado na peça de canto ou numa peça fixa fragiliza a amarração.</summary>
    public sealed class CompensadorLongeDoCanto : IRegraDeModulacao
    {
        public string Id => "compensador-longe-do-canto";
        public string Nome => "Compensador longe do canto";
        public string Descricao => "Evita compensador encostado na peça de canto (ponta que passa) ou numa peça fixa.";
        public TipoDeRegra Tipo => TipoDeRegra.Preferencia;
        public double PesoDeFabrica => 15;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            var pecas = candidato.Pecas;
            var segmento = candidato.Segmento;
            var ocorrencias = 0;

            if (pecas.Count == 0)
                return ResultadoDeRegra.Ok;

            ocorrencias += ContarNaPonta(segmento.PontaInicio, pecas[0], pecas.Count > 1 ? pecas[1] : null);
            ocorrencias += ContarNaPonta(segmento.PontaFim, pecas[^1], pecas.Count > 1 ? pecas[^2] : null);

            return ResultadoDeRegra.Custar(ocorrencias, ocorrencias > 0 ? $"{ocorrencias} compensador(es) junto ao canto ou a peça fixa" : null);
        }

        private static int ContarNaPonta(TipoDePonta ponta, PecaDaLinha naPonta, PecaDaLinha? vizinha)
        {
            if (ponta == TipoDePonta.PecaFixa && naPonta.Cumpre(PapelPeca.Compensador))
                return 1;

            if (ponta == TipoDePonta.Canto && naPonta.Cumpre(PapelPeca.Canto) && vizinha != null && vizinha.Cumpre(PapelPeca.Compensador))
                return 1;

            return 0;
        }
    }
}
