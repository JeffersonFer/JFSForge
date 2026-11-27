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

    /// <summary>
    /// Compensadores (4 e 9) empurrados para o meio da parede — combinado com o usuário (substitui a regra herdada
    /// "compensador fora do miolo", que fazia o contrário). Compensador que não está no miolo (entre inteiros) custa pontos.
    /// Exceção: peça marcada com <see cref="CustoDaPeca.PodeFicarNaAmarracaoDoL"/> (linha 14: o 4) na ponta que para num L,
    /// perpendicular ao bloco que entra no nó.
    /// </summary>
    public sealed class CompensadorNoMeioDaParede : IRegraDeModulacao
    {
        public string Id => "compensador-no-meio-da-parede";
        public string Nome => "Compensador no meio da parede";
        public string Descricao => "Compensador fora do miolo do trecho custa pontos (o 4 pode ficar na amarração do L).";
        public TipoDeRegra Tipo => TipoDeRegra.Preferencia;
        public double PesoDeFabrica => 50;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            var pecas = candidato.Pecas;
            var segmento = candidato.Segmento;
            var tabela = segmento.Linha.CustoDasPecas;
            var quantidade = 0;

            for (var indice = 0; indice < pecas.Count; indice++)
            {
                var peca = pecas[indice];
                if (!peca.Cumpre(PapelPeca.Compensador) || candidato.EstaNoMiolo(indice))
                    continue;

                var naAmarracaoDoL = (indice == 0 && segmento.PontaEhAmarracaoDeL(doInicio: true))
                                  || (indice == pecas.Count - 1 && segmento.PontaEhAmarracaoDeL(doInicio: false));
                if (naAmarracaoDoL && tabela.Da(peca.ComprimentoCm).PodeFicarNaAmarracaoDoL)
                    continue;

                quantidade++;
            }

            return ResultadoDeRegra.Custar(quantidade, quantidade > 0 ? $"{quantidade} compensador(es) fora do meio da parede" : null);
        }
    }


    /// <summary>
    /// Evitar ao máximo compensador (4 ou 9) encostado num 54 — combinado com o usuário. Vale para o 54 fixo do T e da
    /// cruz (ponta do trecho do tipo peça fixa) e para um 54 dentro do próprio trecho (ex.: na quina).
    /// </summary>
    /// <remarks>
    /// Peso 200: acima do 54 na quina (100) e do 9 (30), abaixo do 19 no trecho (300). Não é restrição: se for a única
    /// forma de fechar, o compensador fica ao lado do 54.
    /// </remarks>
    public sealed class CompensadorAoLadoDoCinquentaEQuatro : IRegraDeModulacao
    {
        public string Id => "compensador-ao-lado-do-54";
        public string Nome => "Compensador ao lado do 54";
        public string Descricao => "Compensador (4 ou 9) encostado na peça de 54 — fixa do T/cruz ou dentro do trecho — custa pontos.";
        public TipoDeRegra Tipo => TipoDeRegra.Preferencia;
        public double PesoDeFabrica => 200;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            var pecas = candidato.Pecas;
            var segmento = candidato.Segmento;
            var quantidade = 0;

            if (pecas.Count == 0)
                return ResultadoDeRegra.Ok;

            // Ponta encostada no 54 fixo do T ou da cruz.
            if (segmento.PontaInicio == TipoDePonta.PecaFixa && pecas[0].Cumpre(PapelPeca.Compensador))
                quantidade++;
            if (segmento.PontaFim == TipoDePonta.PecaFixa && pecas[^1].Cumpre(PapelPeca.Compensador))
                quantidade++;

            // 54 dentro do trecho com compensador ao lado.
            for (var indice = 1; indice < pecas.Count; indice++)
            {
                var anteriorEhCompensadorEAtualEh54 = pecas[indice - 1].Cumpre(PapelPeca.Compensador) && pecas[indice].Cumpre(PapelPeca.T);
                var anteriorEh54EAtualEhCompensador = pecas[indice - 1].Cumpre(PapelPeca.T) && pecas[indice].Cumpre(PapelPeca.Compensador);
                if (anteriorEhCompensadorEAtualEh54 || anteriorEh54EAtualEhCompensador)
                    quantidade++;
            }

            return ResultadoDeRegra.Custar(quantidade, quantidade > 0 ? $"{quantidade} compensador(es) ao lado do 54" : null);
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
