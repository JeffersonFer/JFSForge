using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Core.PrimeiraFiada.Regras.Preferencias
{
    /// <summary>
    /// Menos peças: menos juntas, menos mão de obra. Cada peça custa <see cref="Linhas.PesosDaLinha.PorPecaUsada"/>.
    /// Na prática desempata soluções de mesmo custo de peças.
    /// </summary>
    public sealed class MenosPecas : IRegraDeModulacao
    {
        public string Id => "menos-pecas";
        public string Nome => "Menos peças";
        public string Descricao => "Cada peça usada custa o peso 'por peça usada' da linha.";
        public TipoDeRegra Tipo => TipoDeRegra.Preferencia;
        public double PesoDeFabrica => 1;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
            => ResultadoDeRegra.Custar(candidato.Quantidade * candidato.Segmento.Linha.Pesos.PorPecaUsada);
    }

    /// <summary>
    /// Folga na ponta livre (só na opção "folga na ponta livre"): cada centímetro custa
    /// <see cref="Linhas.PesosDaLinha.PorCentimetroDeFolga"/>.
    /// </summary>
    public sealed class FolgaMinima : IRegraDeModulacao
    {
        public string Id => "folga-minima";
        public string Nome => "Folga mínima";
        public string Descricao => "Cada centímetro de folga na ponta livre custa o peso da linha.";
        public TipoDeRegra Tipo => TipoDeRegra.Preferencia;
        public double PesoDeFabrica => 1;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            var custo = candidato.FolgaTotalCm * candidato.Segmento.Linha.Pesos.PorCentimetroDeFolga;
            return ResultadoDeRegra.Custar(custo, custo > 0 ? $"{candidato.FolgaTotalCm:0.#} cm de folga" : null);
        }
    }

    /// <summary>
    /// Juntas variáveis (trecho fora do módulo): cada centímetro somado ou tirado das juntas custa
    /// <see cref="Linhas.PesosDaLinha.PorCentimetroDeJuntaVariavel"/>; junta fora da faixa ideal da configuração
    /// (0,5 a 2 cm) custa <see cref="Linhas.PesosDaLinha.JuntaForaDaFaixaIdeal"/> por junta — só acontece se não houver outro jeito.
    /// </summary>
    public sealed class JuntasVariaveis : IRegraDeModulacao
    {
        public string Id => "juntas-variaveis";
        public string Nome => "Juntas variáveis";
        public string Descricao => "Diferença distribuída nas juntas custa por centímetro; junta fora da faixa ideal custa muito mais.";
        public TipoDeRegra Tipo => TipoDeRegra.Preferencia;
        public double PesoDeFabrica => 1;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            if (!candidato.TemJuntasVariaveis)
                return ResultadoDeRegra.Ok;

            var pesos = candidato.Segmento.Linha.Pesos;
            var quantidadeDeJuntas = candidato.QuantidadeDeJuntasVariaveis;
            var centimetrosAlterados = Math.Abs(candidato.AcrescimoPorJuntaCm) * quantidadeDeJuntas;
            var foraDaFaixaIdeal = !contexto.Configuracao.ForaDoModulo.JuntaNaFaixaIdeal(candidato.JuntaRealCm);

            var custo = centimetrosAlterados * pesos.PorCentimetroDeJuntaVariavel
                      + (foraDaFaixaIdeal ? quantidadeDeJuntas * pesos.JuntaForaDaFaixaIdeal : 0);

            return ResultadoDeRegra.Custar(custo, $"{quantidadeDeJuntas} junta(s) de {candidato.JuntaRealCm:0.##} cm{(foraDaFaixaIdeal ? " (fora da faixa ideal)" : "")}");
        }
    }
}
