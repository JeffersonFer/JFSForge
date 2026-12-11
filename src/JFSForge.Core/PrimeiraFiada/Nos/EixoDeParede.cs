using JFSForge.Core.PrimeiraFiada.Aberturas;
using JFSForge.Core.PrimeiraFiada.Geometria;

namespace JFSForge.Core.PrimeiraFiada.Nos
{
    /// <summary>
    /// Eixo do núcleo de uma parede em planta (D3), como a camada Revit o entrega ao Core.
    /// </summary>
    public sealed class EixoDeParede
    {
        /// <summary>Identificador da parede (na camada Revit, o UniqueId).</summary>
        public string Id { get; }

        public Vetor2 Inicio { get; }
        public Vetor2 Fim { get; }

        /// <summary>Largura do núcleo, em cm.</summary>
        public double EspessuraCm { get; }

        /// <summary>Ordem de criação (na camada Revit, o ElementId). Usada nos desempates "mais antiga / mais nova".</summary>
        public long Ordem { get; }

        public EixoDeParede(string id, Vetor2 inicio, Vetor2 fim, double espessuraCm, long ordem = 0)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("A parede precisa de um Id.", nameof(id));

            if (inicio.DistanciaAte(fim) < 1e-6)
                throw new ArgumentException($"Parede {id} com comprimento nulo.");

            if (espessuraCm <= 0)
                throw new ArgumentOutOfRangeException(nameof(espessuraCm), "A espessura deve ser positiva.");

            Id = id;
            Inicio = inicio;
            Fim = fim;
            EspessuraCm = espessuraCm;
            Ordem = ordem;
        }

        /// <summary>Portas e janelas da parede (D17), em ordem do início para o fim.</summary>
        public IReadOnlyList<AberturaNaParede> Aberturas { get; private init; } = Array.Empty<AberturaNaParede>();

        /// <summary>Como a parede é citada nas mensagens ao usuário: o nome da elevação dela (a camada Revit preenche).</summary>
        public string Nome { get => _nome ?? $"Parede {Id}"; init => _nome = value; }
        private readonly string? _nome;

        /// <summary>O mesmo eixo com estas aberturas (ordenadas pelo início).</summary>
        public EixoDeParede ComAberturas(IEnumerable<AberturaNaParede> aberturas)
            => new(Id, Inicio, Fim, EspessuraCm, Ordem) { Aberturas = aberturas.OrderBy(abertura => abertura.InicioCm).ToList(), Nome = Nome };

        public double ComprimentoCm => Inicio.DistanciaAte(Fim);

        /// <summary>Direção unitária do início para o fim.</summary>
        public Vetor2 Direcao => (Fim - Inicio).Unitario;

        /// <summary>Ponto do eixo na posição <paramref name="sCm"/> medida a partir do início (pode extrapolar o segmento).</summary>
        public Vetor2 PontoEm(double sCm) => Inicio + Direcao * sCm;

        /// <summary>Posição da projeção de <paramref name="p"/> sobre o eixo, medida a partir do início.</summary>
        public double PosicaoDe(Vetor2 p) => (p - Inicio).Ponto(Direcao);

        public override string ToString() => $"{Id} {Inicio}→{Fim} e={EspessuraCm}";
    }
}
