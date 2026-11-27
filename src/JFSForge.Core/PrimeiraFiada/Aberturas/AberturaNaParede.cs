namespace JFSForge.Core.PrimeiraFiada.Aberturas
{
    public enum TipoDeAbertura
    {
        Porta,
        Janela
    }

    /// <summary>
    /// Porta ou janela de uma parede (D17), como a camada Revit a entrega ao Core: posição dos batentes medida no eixo do
    /// núcleo a partir do início da parede, e altura medida a partir da base da parede.
    /// </summary>
    public sealed class AberturaNaParede
    {
        /// <summary>Identificador (na camada Revit, o ElementId da porta ou janela).</summary>
        public string Id { get; }

        public TipoDeAbertura Tipo { get; }

        /// <summary>Batente mais perto do início da parede (cm, no eixo).</summary>
        public double InicioCm { get; }

        /// <summary>Batente mais perto do fim da parede (cm, no eixo).</summary>
        public double FimCm { get; }

        /// <summary>Altura da base do vão acima da base da parede (cm): 0 na porta, o peitoril na janela.</summary>
        public double BaseCm { get; }

        /// <summary>Altura do topo do vão acima da base da parede (cm).</summary>
        public double TopoCm { get; }

        public AberturaNaParede(string id, TipoDeAbertura tipo, double inicioCm, double fimCm, double baseCm, double topoCm)
        {
            if (fimCm <= inicioCm)
                throw new ArgumentException($"Abertura {id}: o fim ({fimCm}) precisa estar depois do início ({inicioCm}).");

            if (topoCm <= baseCm)
                throw new ArgumentException($"Abertura {id}: o topo ({topoCm}) precisa estar acima da base ({baseCm}).");

            Id = id;
            Tipo = tipo;
            InicioCm = inicioCm;
            FimCm = fimCm;
            BaseCm = baseCm;
            TopoCm = topoCm;
        }

        public double LarguraCm => FimCm - InicioCm;

        /// <summary>O vão atravessa a faixa de altura [<paramref name="deCm"/>, <paramref name="ateCm"/>] (ex.: a de uma fiada).</summary>
        public bool CortaAFaixa(double deCm, double ateCm) => BaseCm < ateCm && TopoCm > deCm;

        /// <summary>A mesma abertura medida a partir do outro extremo de uma parede de comprimento <paramref name="comprimentoDaParedeCm"/>.</summary>
        public AberturaNaParede Invertida(double comprimentoDaParedeCm)
            => new(Id, Tipo, comprimentoDaParedeCm - FimCm, comprimentoDaParedeCm - InicioCm, BaseCm, TopoCm);

        public override string ToString() => $"{Tipo} {Id} {InicioCm:0.#}→{FimCm:0.#} (base {BaseCm:0.#}, topo {TopoCm:0.#})";
    }
}
