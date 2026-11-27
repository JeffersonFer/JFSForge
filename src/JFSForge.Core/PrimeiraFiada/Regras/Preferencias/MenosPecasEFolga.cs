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
    /// Prefere fechar exatamente: cada centímetro de folga na ponta livre ou de acréscimo nas juntas custa
    /// <see cref="Linhas.PesosDaLinha.PorCentimetroDeFolga"/>.
    /// </summary>
    public sealed class FolgaMinima : IRegraDeModulacao
    {
        public string Id => "folga-minima";
        public string Nome => "Folga mínima";
        public string Descricao => "Cada centímetro de folga na ponta ou de acréscimo nas juntas custa o peso da linha.";
        public TipoDeRegra Tipo => TipoDeRegra.Preferencia;
        public double PesoDeFabrica => 1;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            var juntas = Math.Max(0, candidato.Quantidade - 1);
            var centimetros = candidato.FolgaTotalCm + candidato.AcrescimoPorJuntaCm * juntas;
            var custo = centimetros * candidato.Segmento.Linha.Pesos.PorCentimetroDeFolga;

            return ResultadoDeRegra.Custar(custo, custo > 0 ? $"{centimetros:0.#} cm de folga/acréscimo" : null);
        }
    }
}
