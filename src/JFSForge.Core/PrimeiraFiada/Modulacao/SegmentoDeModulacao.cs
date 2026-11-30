using JFSForge.Core.PrimeiraFiada.Aberturas;
using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Nos;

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
        PecaFixa,

        /// <summary>
        /// Zona dentro de um vão, junto da peça do batente (D17): a junta com ela já está descontada e fica sempre com 1 cm
        /// (o ajuste fica entre os blocos de dentro do vão).
        /// </summary>
        Batente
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

        /// <summary>Tipo do encontro na ponta do início (L, T, cruz…); null se desconhecido.</summary>
        public TipoDeNo? NoDoInicio { get; }

        /// <summary>Tipo do encontro na ponta do fim; null se desconhecido.</summary>
        public TipoDeNo? NoDoFim { get; }

        /// <summary>Portas e janelas que tocam o segmento (D17), em ordem; vazio se não houver.</summary>
        public IReadOnlyList<VaoNoSegmento> Vaos { get; }

        /// <summary>1 ou 2: de qual fiada é o segmento (decide se o vão corta esta fiada).</summary>
        public int NumeroDaFiada { get; }

        public bool TemVaos => Vaos.Count > 0;

        public SegmentoDeModulacao(LinhaDeBlocos linha, double comprimentoCm, TipoDePonta pontaInicio, TipoDePonta pontaFim, string descricao = "",
                                   TipoDeNo? noDoInicio = null, TipoDeNo? noDoFim = null,
                                   IReadOnlyList<VaoNoSegmento>? vaos = null, int numeroDaFiada = 1)
        {
            Vaos = vaos ?? Array.Empty<VaoNoSegmento>();
            NumeroDaFiada = numeroDaFiada;
            Linha = linha ?? throw new ArgumentNullException(nameof(linha));

            if (comprimentoCm < 0)
                throw new ArgumentOutOfRangeException(nameof(comprimentoCm), "Comprimento negativo.");

            ComprimentoCm = comprimentoCm;
            PontaInicio = pontaInicio;
            PontaFim = pontaFim;
            Descricao = descricao;
            NoDoInicio = noDoInicio;
            NoDoFim = noDoFim;
        }

        public bool AlgumaPontaLivre => PontaInicio == TipoDePonta.Livre || PontaFim == TipoDePonta.Livre;

        /// <summary>O mesmo segmento com outra linha de blocos (ex.: liberar todos os blocos no fallback de trecho vazio).</summary>
        public SegmentoDeModulacao ComLinha(LinhaDeBlocos linha)
            => new(linha, ComprimentoCm, PontaInicio, PontaFim, Descricao, NoDoInicio, NoDoFim, Vaos, NumeroDaFiada);

        /// <summary>
        /// A ponta para encostada, perpendicular, no 54 da outra parede: encontro num T (esta é o pé) ou numa cruz
        /// (esta é a que para) — nesses encontros a parede que passa leva o 54 centrado.
        /// </summary>
        public bool PontaEncostaNo54(bool doInicio)
        {
            var (ponta, no) = doInicio ? (PontaInicio, NoDoInicio) : (PontaFim, NoDoFim);
            return ponta == TipoDePonta.Encontro && (no is TipoDeNo.T or TipoDeNo.Cruz);
        }

        /// <summary>A ponta para na face da outra parede num L (amarração do L).</summary>
        public bool PontaEhAmarracaoDeL(bool doInicio)
        {
            var (ponta, no) = doInicio ? (PontaInicio, NoDoInicio) : (PontaFim, NoDoFim);
            return ponta == TipoDePonta.Encontro && no == TipoDeNo.L;
        }

        public override string ToString() => $"{Descricao} {ComprimentoCm:0.##} cm {PontaInicio}→{PontaFim} ({Linha.Id})";
    }
}
