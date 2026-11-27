namespace JFSForge.Core.PrimeiraFiada.Configuracao
{
    /// <summary>
    /// Tolerâncias de calibração (seção "Avançado" da janela de configurações).
    /// Cada uma tem faixa válida e valor de fábrica em <see cref="FaixaValida"/>.
    /// </summary>
    public sealed class Tolerancias
    {
        public static readonly FaixaValida FaixaParalelismo =
            new(0.01, 5, 0.5, "graus", "Desvio angular máximo para considerar bloco e parede paralelos, ou um encontro a 90°.");

        public static readonly FaixaValida FaixaAgrupamentoDeNos =
            new(0.5, 10, 3, "cm", "Distância máxima para juntar pontos de encontro num mesmo nó.");

        public static readonly FaixaValida FaixaPontaQuaseEncostada =
            new(0, 15, 3, "cm", "Folga além da meia espessura para considerar que a ponta de uma parede encosta no eixo da outra.");

        public static readonly FaixaValida FaixaMargemDeVizinhas =
            new(20, 500, 100, "cm", "Margem em planta, em volta das paredes processadas, para buscar as vizinhas.");

        public static readonly FaixaValida FaixaEspessuraDoNucleo =
            new(0.1, 2, 0.5, "cm", "Diferença máxima entre a largura do núcleo da parede e a espessura de uma linha de blocos.");

        public static readonly FaixaValida FaixaFechamento =
            new(0.01, 1, 0.2, "cm", "Diferença abaixo da qual um segmento é considerado fechado exatamente (sem folga).");

        public double ParalelismoGraus { get; set; } = FaixaParalelismo.Fabrica;

        public double FechamentoCm { get; set; } = FaixaFechamento.Fabrica;

        public double AgrupamentoDeNosCm { get; set; } = FaixaAgrupamentoDeNos.Fabrica;

        public double PontaQuaseEncostadaCm { get; set; } = FaixaPontaQuaseEncostada.Fabrica;

        public double MargemDeVizinhasCm { get; set; } = FaixaMargemDeVizinhas.Fabrica;

        public double EspessuraDoNucleoCm { get; set; } = FaixaEspessuraDoNucleo.Fabrica;

        internal void Validar(List<string> correcoes)
        {
            ParalelismoGraus = ConfiguracaoPrimeiraFiada.Ajustar(ParalelismoGraus, FaixaParalelismo, "Tolerância de paralelismo", correcoes);
            AgrupamentoDeNosCm = ConfiguracaoPrimeiraFiada.Ajustar(AgrupamentoDeNosCm, FaixaAgrupamentoDeNos, "Agrupamento de nós", correcoes);
            PontaQuaseEncostadaCm = ConfiguracaoPrimeiraFiada.Ajustar(PontaQuaseEncostadaCm, FaixaPontaQuaseEncostada, "Ponta quase encostada", correcoes);
            MargemDeVizinhasCm = ConfiguracaoPrimeiraFiada.Ajustar(MargemDeVizinhasCm, FaixaMargemDeVizinhas, "Margem de vizinhas", correcoes);
            EspessuraDoNucleoCm = ConfiguracaoPrimeiraFiada.Ajustar(EspessuraDoNucleoCm, FaixaEspessuraDoNucleo, "Tolerância de espessura do núcleo", correcoes);
            FechamentoCm = ConfiguracaoPrimeiraFiada.Ajustar(FechamentoCm, FaixaFechamento, "Tolerância de fechamento", correcoes);
        }
    }
}
