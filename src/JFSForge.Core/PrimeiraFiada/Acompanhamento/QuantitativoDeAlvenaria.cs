namespace JFSForge.Core.PrimeiraFiada.Acompanhamento
{
    /// <summary>
    /// Quantitativo de alvenaria de um instantâneo (janela "Acompanhar", seção "Taxas de alvenaria"). Um arquivo = um
    /// pavimento, então é um quantitativo só, calculado de três formas: real, simulado sem blocos e simulado de
    /// pilaretes. Os simulados ainda não são calculados (ficam nulos).
    /// </summary>
    public sealed class AlvenariaDoRegistro
    {
        public QuantitativoDeAlvenaria Real { get; set; } = new();
        public QuantitativoDeAlvenaria? SemBlocos { get; set; }
        public QuantitativoDeAlvenaria? Pilaretes { get; set; }
    }

    /// <summary>
    /// Área de parede, aço e graute de uma forma de cálculo. Aço e graute ficam nulos enquanto não são calculados.
    /// </summary>
    public sealed class QuantitativoDeAlvenaria
    {
        /// <summary>Área de parede (m²) = área dos blocos + área das aberturas estruturais.</summary>
        public double AreaM2 => AreaDosBlocosM2 + AreaDasAberturasM2;

        /// <summary>Soma do "Área do Bloco" dos enrijecedores estruturais com Comentário de tipo começando em "BE" (m²).</summary>
        public double AreaDosBlocosM2 { get; set; }

        /// <summary>Soma de largura bruta × altura bruta das portas e janelas com Comentário de tipo "Estrutural" (m²).</summary>
        public double AreaDasAberturasM2 { get; set; }

        /// <summary>Enrijecedores "BE" sem o parâmetro "Área do Bloco" (ficaram de fora da soma).</summary>
        public int BlocosSemArea { get; set; }

        /// <summary>Portas e janelas "Estrutural" sem largura ou altura bruta (ficaram de fora da soma).</summary>
        public int AberturasSemMedida { get; set; }

        /// <summary>Aço total (kg); nulo enquanto não é calculado. No real = vertical + horizontal.</summary>
        public double? AcoKg { get; set; }

        /// <summary>Soma da "Massa" dos Equipamentos especiais com Comentário de tipo "Barra Vertical" (kg).</summary>
        public double? AcoVerticalKg { get; set; }

        /// <summary>Soma da "Massa" dos Equipamentos especiais com Comentário de tipo "Barra Horizontal" (kg).</summary>
        public double? AcoHorizontalKg { get; set; }

        /// <summary>Barras (vertical ou horizontal) sem o parâmetro "Massa" (ficaram de fora da soma).</summary>
        public int BarrasSemMassa { get; set; }

        /// <summary>Graute total (m³); nulo enquanto não é calculado. No real = pilaretes + graute horizontal.</summary>
        public double? GrauteM3 { get; set; }

        /// <summary>Soma do "Volume" dos Modelos genéricos com Comentário de tipo "Pilarete" (m³).</summary>
        public double? GrauteDosPilaretesM3 { get; set; }

        /// <summary>Soma do "Volume" dos Quadros estruturais com Comentário de tipo "Graute Horizontal" (m³).</summary>
        public double? GrauteHorizontalM3 { get; set; }

        /// <summary>Pilaretes e grautes horizontais sem o parâmetro "Volume" (ficaram de fora da soma).</summary>
        public int GrautesSemVolume { get; set; }
    }
}
