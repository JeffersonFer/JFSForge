namespace JFSForge.Core.PrimeiraFiada.Geometria
{
    /// <summary>
    /// Ponto ou vetor no plano, em centímetros. Toda a geometria do Core é 2D em planta;
    /// a camada Revit converte de/para XYZ (pés).
    /// </summary>
    public readonly record struct Vetor2(double X, double Y)
    {
        public static readonly Vetor2 Zero = new(0, 0);

        public double Comprimento => Math.Sqrt(X * X + Y * Y);

        /// <summary>Vetor de comprimento 1 na mesma direção. Lança exceção para o vetor nulo.</summary>
        public Vetor2 Unitario
        {
            get
            {
                var c = Comprimento;
                if (c < 1e-12)
                    throw new InvalidOperationException("Vetor nulo não tem direção.");
                return new Vetor2(X / c, Y / c);
            }
        }

        /// <summary>Perpendicular à esquerda (rotação de +90°).</summary>
        public Vetor2 Perpendicular => new(-Y, X);

        public double Ponto(Vetor2 outro) => X * outro.X + Y * outro.Y;

        /// <summary>Componente Z do produto vetorial (positivo se <paramref name="outro"/> está à esquerda).</summary>
        public double Vetorial(Vetor2 outro) => X * outro.Y - Y * outro.X;

        public double DistanciaAte(Vetor2 outro) => (this - outro).Comprimento;

        /// <summary>Ângulo entre duas direções, de 0° a 180°.</summary>
        public static double AnguloEntreGraus(Vetor2 a, Vetor2 b)
        {
            var cos = a.Unitario.Ponto(b.Unitario);
            cos = Math.Max(-1.0, Math.Min(1.0, cos));
            return Math.Acos(cos) * 180.0 / Math.PI;
        }

        public static Vetor2 operator +(Vetor2 a, Vetor2 b) => new(a.X + b.X, a.Y + b.Y);
        public static Vetor2 operator -(Vetor2 a, Vetor2 b) => new(a.X - b.X, a.Y - b.Y);
        public static Vetor2 operator -(Vetor2 a) => new(-a.X, -a.Y);
        public static Vetor2 operator *(Vetor2 a, double k) => new(a.X * k, a.Y * k);
        public static Vetor2 operator *(double k, Vetor2 a) => new(a.X * k, a.Y * k);

        public override string ToString() => $"({X:0.##}, {Y:0.##})";
    }
}
