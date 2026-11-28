namespace JFSForge.Core.PrimeiraFiada.Aberturas
{
    /// <summary>Como a peça de fora encontra o batente (D17).</summary>
    public enum EncontroComOBatente
    {
        /// <summary>A peça de fora termina exatamente no batente e fica inteira; o bloco de dentro começa a uma junta dele.</summary>
        Faceando,

        /// <summary>A peça cruza o batente: o recorte deixa só a sobra do lado de fora.</summary>
        Atravessando,

        /// <summary>
        /// A última peça de fora termina antes do batente e nenhuma o atravessa: fica um vão entre o bloco e o batente
        /// (fora da regra). <see cref="BatenteNoTrecho.SobraForaCm"/> guarda a distância.
        /// </summary>
        Afastado,

        /// <summary>
        /// Zona de fora menor que um meio bloco com a junta (vão colado no nó): ali valem compensadores e combinações
        /// deles, sem a regra do batente.
        /// </summary>
        VaoPertoDoNo
    }

    /// <summary>
    /// Um batente de vão dentro de um candidato, medido pelo lado de fora (D17): qual peça fica encostada nele e quanto
    /// dela sobra depois do recorte. As regras do batente leem só isto.
    /// </summary>
    public sealed class BatenteNoTrecho
    {
        public VaoNoSegmento Vao { get; }

        /// <summary>
        /// True: batente do início do vão (o lado de fora fica para o início do segmento). False: batente do fim do vão
        /// (o lado de fora fica para o fim do segmento).
        /// </summary>
        public bool LadoDoInicioDoVao { get; }

        /// <summary>Posição do batente a partir do início do segmento (cm).</summary>
        public double PosicaoCm { get; }

        /// <summary>Espaço do lado de fora, do batente até a ponta do segmento (cm).</summary>
        public double ZonaDeForaCm { get; }

        public EncontroComOBatente Encontro { get; }

        /// <summary>Índice da peça encostada no batente pelo lado de fora; null se não há peça ali (vão perto do nó sem peça).</summary>
        public int? IndiceDaPeca { get; }

        /// <summary>
        /// Comprimento da peça que fica do lado de fora depois do recorte: a peça inteira (faceando) ou só a sobra
        /// (atravessando). Zero se não há peça.
        /// </summary>
        public double SobraForaCm { get; }

        public BatenteNoTrecho(VaoNoSegmento vao, bool ladoDoInicioDoVao, double posicaoCm, double zonaDeForaCm,
                               EncontroComOBatente encontro, int? indiceDaPeca, double sobraForaCm)
        {
            Vao = vao;
            LadoDoInicioDoVao = ladoDoInicioDoVao;
            PosicaoCm = posicaoCm;
            ZonaDeForaCm = zonaDeForaCm;
            Encontro = encontro;
            IndiceDaPeca = indiceDaPeca;
            SobraForaCm = sobraForaCm;
        }

        public override string ToString()
            => $"{Vao.Tipo} {Vao.AberturaId} batente {(LadoDoInicioDoVao ? "início" : "fim")} em {PosicaoCm:0.#}: {Encontro}, sobra {SobraForaCm:0.#}";
    }
}
