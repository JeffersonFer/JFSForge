using JFSForge.Core.PrimeiraFiada.Linhas;

namespace JFSForge.Core.PrimeiraFiada.Modulacao
{
    /// <summary>Condição de cada ponta de um segmento a preencher.</summary>
    public enum TipoDePonta
    {
        /// <summary>Ponta livre da parede (aceita folga, conforme a configuração).</summary>
        Livre,

        /// <summary>A parede para na face de outra (a junta com a outra parede já está descontada do segmento).</summary>
        Encontro,

        /// <summary>A parede passa no canto: a ponta fica rente à face externa da outra parede e leva a peça de canto.</summary>
        Canto,

        /// <summary>A ponta encosta numa peça fixa (ex.: peça de T); a junta com ela já está descontada do segmento.</summary>
        PecaFixa
    }

    /// <summary>
    /// Um intervalo contínuo de uma fiada a ser preenchido com peças: o problema de uma dimensão que o gerador resolve.
    /// </summary>
    /// <remarks>
    /// O comprimento é o espaço útil, de face a face: a primeira peça começa em 0 e a última termina em
    /// <see cref="ComprimentoCm"/> (menos a folga, se houver). Juntas com elementos vizinhos já foram descontadas
    /// por quem montou o segmento (etapa 3b).
    /// </remarks>
    public sealed class SegmentoDeModulacao
    {
        public LinhaDeBlocos Linha { get; }
        public double ComprimentoCm { get; }
        public TipoDePonta PontaInicio { get; }
        public TipoDePonta PontaFim { get; }

        /// <summary>Texto para relatórios (ex.: "Parede 123, trecho 2, fiada 1").</summary>
        public string Descricao { get; }

        public SegmentoDeModulacao(LinhaDeBlocos linha, double comprimentoCm, TipoDePonta pontaInicio, TipoDePonta pontaFim, string descricao = "")
        {
            Linha = linha ?? throw new ArgumentNullException(nameof(linha));

            if (comprimentoCm < 0)
                throw new ArgumentOutOfRangeException(nameof(comprimentoCm), "Comprimento negativo.");

            ComprimentoCm = comprimentoCm;
            PontaInicio = pontaInicio;
            PontaFim = pontaFim;
            Descricao = descricao;
        }

        public bool AlgumaPontaLivre => PontaInicio == TipoDePonta.Livre || PontaFim == TipoDePonta.Livre;

        public override string ToString() => $"{Descricao} {ComprimentoCm:0.##} cm {PontaInicio}→{PontaFim} ({Linha.Id})";
    }
}
