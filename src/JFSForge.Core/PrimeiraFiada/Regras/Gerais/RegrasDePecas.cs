using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Core.PrimeiraFiada.Regras.Gerais
{
    /// <summary>Regra 5 — menos peças: menos juntas, menos mão de obra.</summary>
    public sealed class MenosPecas : IRegraDeModulacao
    {
        public string Id => "menos-pecas";
        public string Nome => "Menos peças";
        public string Descricao => "Cada peça custa um ponto.";
        public TipoDeRegra Tipo => TipoDeRegra.Preferencia;
        public double PesoDeFabrica => 1;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
            => ResultadoDeRegra.Custar(candidato.Quantidade);
    }

    /// <summary>Regra 6 — menos compensadores: peças frágeis, que quebram o ritmo da paginação.</summary>
    public sealed class MenosCompensadores : IRegraDeModulacao
    {
        public string Id => "menos-compensadores";
        public string Nome => "Menos compensadores";
        public string Descricao => "Cada compensador custa pontos.";
        public TipoDeRegra Tipo => TipoDeRegra.Preferencia;
        public double PesoDeFabrica => 10;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            var quantidade = candidato.Pecas.Count(peca => peca.Cumpre(PapelPeca.Compensador));
            return ResultadoDeRegra.Custar(quantidade, quantidade > 0 ? $"{quantidade} compensador(es)" : null);
        }
    }

    /// <summary>Regra 7 — compensador nas pontas, nunca no miolo da parede.</summary>
    public sealed class CompensadorForaDoMiolo : IRegraDeModulacao
    {
        public string Id => "compensador-fora-do-miolo";
        public string Nome => "Compensador fora do miolo";
        public string Descricao => "Compensador entre blocos inteiros custa pontos.";
        public TipoDeRegra Tipo => TipoDeRegra.Preferencia;
        public double PesoDeFabrica => 20;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            var quantidade = 0;
            for (var indice = 0; indice < candidato.Pecas.Count; indice++)
                if (candidato.Pecas[indice].Cumpre(PapelPeca.Compensador) && candidato.EstaNoMiolo(indice))
                    quantidade++;

            return ResultadoDeRegra.Custar(quantidade, quantidade > 0 ? $"{quantidade} compensador(es) no miolo" : null);
        }
    }

    /// <summary>Regra 8 — nada de dois compensadores lado a lado.</summary>
    public sealed class CompensadoresSeparados : IRegraDeModulacao
    {
        public string Id => "compensadores-separados";
        public string Nome => "Compensadores separados";
        public string Descricao => "Dois compensadores vizinhos custam pontos (prefira uma peça maior).";
        public TipoDeRegra Tipo => TipoDeRegra.Preferencia;
        public double PesoDeFabrica => 20;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            var quantidade = 0;
            for (var indice = 1; indice < candidato.Pecas.Count; indice++)
                if (candidato.Pecas[indice].Cumpre(PapelPeca.Compensador) && candidato.Pecas[indice - 1].Cumpre(PapelPeca.Compensador))
                    quantidade++;

            return ResultadoDeRegra.Custar(quantidade, quantidade > 0 ? $"{quantidade} par(es) de compensadores vizinhos" : null);
        }
    }

    /// <summary>Regra 10 — miolo de inteiros: meio-bloco e peças especiais ficam nas pontas.</summary>
    public sealed class MioloDeInteiros : IRegraDeModulacao
    {
        public string Id => "miolo-de-inteiros";
        public string Nome => "Miolo de inteiros";
        public string Descricao => "Peça especial (que não é inteiro nem compensador) entre blocos inteiros custa pontos.";
        public TipoDeRegra Tipo => TipoDeRegra.Preferencia;
        public double PesoDeFabrica => 5;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            var quantidade = 0;
            for (var indice = 0; indice < candidato.Pecas.Count; indice++)
            {
                var peca = candidato.Pecas[indice];
                if (!peca.Cumpre(PapelPeca.Inteiro) && !peca.Cumpre(PapelPeca.Compensador) && candidato.EstaNoMiolo(indice))
                    quantidade++;
            }

            return ResultadoDeRegra.Custar(quantidade, quantidade > 0 ? $"{quantidade} peça(s) especial(is) no miolo" : null);
        }
    }
}
