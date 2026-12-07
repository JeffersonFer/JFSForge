namespace JFSForge.Core.Elevacoes
{
    /// <summary>
    /// Uma parede paralela à elevação, nas coordenadas da vista (cm): X ao longo da vista, Y para cima, Profundidade do
    /// plano da vista para dentro (até o eixo da parede). FaceVoltada: a face interna dela está para o lado de quem olha
    /// (como nas elevações que o plugin cria).
    /// </summary>
    public sealed record CandidataAParede(
        long Id, double XMin, double XMax, double YMin, double YMax, double Profundidade, double Espessura, bool FaceVoltada)
    {
        public double FaceDaFrente => Profundidade - Espessura / 2;
        public double FaceDeTras => Profundidade + Espessura / 2;
    }

    /// <summary>O que a elevação enxerga (cm): o crop (X e Y) e o recorte distante (profundidade a partir do plano).</summary>
    public sealed record RecorteDaVista(double XMin, double XMax, double YMin, double YMax, double Fundo);

    /// <summary>
    /// Qual parede uma elevação sem vínculo mostra. A elevação do plugin fica 0,25 cm antes da face e vai até a
    /// espessura + 0,5 cm: a parede dela cabe inteira no recorte (comprimento, altura e espessura) e uma vizinha
    /// paralela fica de fora ou só em parte. Ordem: a mais inteira dentro do recorte; empatando, a da frente (que
    /// esconde as outras); depois a de face interna voltada para a vista; depois a mais perto do meio do crop.
    /// </summary>
    public static class InferenciaDeParede
    {
        /// <summary>Folga de medida (cm): faces e pontas a até 1 cm fora do recorte contam como dentro.</summary>
        public const double Tolerancia = 1;

        /// <summary>
        /// Até onde (cm) a face da frente pode estar do plano da vista (as do plugin ficam a 0,25 cm; as feitas à mão, quase
        /// encostadas): uma elevação lançada mais longe que isso de qualquer parede não
        /// mostra a parede de ninguém (fica sem parede: vincular à mão, marcar como detalhe ou apagar).
        /// </summary>
        public const double DistanciaMaxima = 5;

        /// <summary>Afastamento (cm) do plano da elevação até a face da parede com que o plugin cria as elevações.</summary>
        public const double AfastamentoDoPlugin = 0.25;

        /// <summary>Acima disto (cm), a elevação vinculada fica com aviso: pode ser a parede errada ou o marcador fora do lugar.</summary>
        public const double AfastamentoSemAviso = 0.30;

        /// <summary>
        /// A elevação está mais longe da face da parede que o plugin deixaria (ou o plano entrou na parede): vale conferir.
        /// </summary>
        public static bool AfastamentoSuspeito(double afastamentoCm) =>
            afastamentoCm > AfastamentoSemAviso + 1e-3 || afastamentoCm < -1e-3;

        public static long? Escolher(RecorteDaVista recorte, IEnumerable<CandidataAParede> candidatas) =>
            candidatas
                .Select(candidata => (Candidata: candidata, Fracao: FracaoVisivel(recorte, candidata)))
                .Where(item => item.Fracao > 0 && item.Candidata.FaceDaFrente <= DistanciaMaxima)
                .OrderByDescending(item => item.Fracao >= 0.99)
                .ThenByDescending(item => Math.Round(item.Fracao, 2))
                .ThenBy(item => Math.Round(Math.Max(item.Candidata.FaceDaFrente, 0)))
                .ThenByDescending(item => item.Candidata.FaceVoltada)
                .ThenBy(item => Math.Abs((item.Candidata.XMin + item.Candidata.XMax) / 2 - (recorte.XMin + recorte.XMax) / 2))
                .Select(item => (long?)item.Candidata.Id)
                .FirstOrDefault();

        /// <summary>
        /// Quanto da parede está dentro do recorte, de 0 a 1: o produto das partes dentro no comprimento, na altura e na
        /// espessura. 1 = inteira. 0 = não aparece (fora numa das três).
        /// </summary>
        public static double FracaoVisivel(RecorteDaVista recorte, CandidataAParede parede) =>
            Dentro(parede.XMin, parede.XMax, recorte.XMin, recorte.XMax)
            * Dentro(parede.YMin, parede.YMax, recorte.YMin, recorte.YMax)
            * Dentro(parede.FaceDaFrente, parede.FaceDeTras, 0, recorte.Fundo);

        /// <summary>Parte de [inicio, fim] dentro de [de, ate] (com a tolerância); trecho sem tamanho: 1 ou 0.</summary>
        private static double Dentro(double inicio, double fim, double de, double ate)
        {
            var tamanho = fim - inicio;
            var sobra = Math.Min(fim, ate + Tolerancia) - Math.Max(inicio, de - Tolerancia);
            if (tamanho <= 1e-9)
                return sobra >= 0 ? 1 : 0;
            return Math.Clamp(sobra / tamanho, 0, 1);
        }
    }
}
