using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Core.PrimeiraFiada.Regras.Preferencias
{
    /// <summary>Menos peças: menos juntas, menos mão de obra. Desempata candidatos de mesmo custo de peças.</summary>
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

    /// <summary>Compensador nas pontas do trecho, não entre blocos inteiros.</summary>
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

    /// <summary>Nada de dois compensadores lado a lado.</summary>
    public sealed class CompensadoresSeparados : IRegraDeModulacao
    {
        public string Id => "compensadores-separados";
        public string Nome => "Compensadores separados";
        public string Descricao => "Dois compensadores vizinhos custam pontos.";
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

    /// <summary>Prefere fechar exatamente: folga e acréscimo nas juntas custam por centímetro.</summary>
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
