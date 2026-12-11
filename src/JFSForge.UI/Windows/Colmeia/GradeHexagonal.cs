namespace JFSForge.UI.Windows.Colmeia
{
    /// <summary>Célula da grade hexagonal em coordenadas axiais (q, r), hexágono com a ponta para cima.</summary>
    public readonly record struct Hex(int Q, int R)
    {
        private static readonly Hex[] Direcoes =
        {
            new(1, 0), new(1, -1), new(0, -1), new(-1, 0), new(-1, 1), new(0, 1),
        };

        public IEnumerable<Hex> Vizinhos()
        {
            var (q, r) = (Q, R);
            return Direcoes.Select(d => new Hex(q + d.Q, r + d.R));
        }

        /// <summary>Centro em pixels para um hexágono de raio <paramref name="raio"/> (centro → vértice).</summary>
        public (double X, double Y) Centro(double raio) =>
            (raio * Math.Sqrt(3) * (Q + R / 2.0), raio * 1.5 * R);
    }

    /// <summary>
    /// Onde cada célula nasce na colmeia (G15). O núcleo (contador, OK, Cancelar) fica no centro; as edições crescem
    /// coladas nele. Células do mesmo favo (parede/família) ficam juntas; um favo novo nasce encostado no favo de origem
    /// (cadeia) ou, sem origem, o mais perto possível do centro.
    /// </summary>
    public sealed class GradeHexagonal
    {
        private readonly Dictionary<Hex, string> _ocupadas = new();

        public const string FavoDoNucleo = "";

        public GradeHexagonal(IEnumerable<Hex> nucleo)
        {
            foreach (var hex in nucleo)
                _ocupadas[hex] = FavoDoNucleo;
        }

        public IReadOnlyDictionary<Hex, string> Ocupadas => _ocupadas;

        public void Liberar(Hex hex) => _ocupadas.Remove(hex);

        /// <summary>Tira a posição do alcance das células (botões extras em volta do núcleo).</summary>
        public void Reservar(Hex hex) => _ocupadas[hex] = FavoDoNucleo;

        /// <summary>Favo dono da célula, ou null se está livre.</summary>
        public string? FavoDe(Hex hex) => _ocupadas.TryGetValue(hex, out var favo) ? favo : null;

        /// <summary>Reserva e devolve a célula da próxima edição do favo <paramref name="favo"/>.</summary>
        public Hex Ocupar(string favo, string? favoDeOrigem = null)
        {
            var doFavo = Celulas(favo);
            var escolhida = doFavo.Count > 0 ? Crescer(favo, doFavo) : Semear(favo, favoDeOrigem);
            _ocupadas[escolhida] = favo;
            return escolhida;
        }

        /// <summary>
        /// Próxima célula de um favo que já existe: compacta (perto do centroide, encaixada entre células do próprio favo)
        /// e longe dos outros favos — cada favo cresce como um bloco só, sem se misturar.
        /// </summary>
        private Hex Crescer(string favo, List<Hex> doFavo)
        {
            var (cx, cy) = Centroide(doFavo);
            return Melhor(LivresEmVolta(doFavo), h =>
            {
                var (x, y) = h.Centro(1);
                return Distancia(x, y, cx, cy)
                    + 1.6 * VizinhosDeOutros(h, favo)
                    - 1.1 * h.Vizinhos().Count(v => FavoDe(v) == favo)
                    + 0.05 * Distancia(x, y, 0, 0);
            });
        }

        /// <summary>
        /// Primeira célula de um favo. Com origem (cadeia): colada no favo de origem, do lado de fora da colmeia e com
        /// espaço livre em volta para crescer. Sem origem: colada no núcleo/colmeia, o mais perto do centro.
        /// </summary>
        private Hex Semear(string favo, string? favoDeOrigem)
        {
            var origem = favoDeOrigem is null ? new List<Hex>() : Celulas(favoDeOrigem);
            if (origem.Count == 0)
                return Melhor(LivresEmVolta(_ocupadas.Keys.ToList()), h =>
                {
                    var (x, y) = h.Centro(1);
                    return Distancia(x, y, 0, 0) + 1.6 * VizinhosDeOutros(h, favo, toleraNucleo: true) - 0.4 * Livres(h);
                });

            return Melhor(LivresEmVolta(origem), h =>
            {
                var (x, y) = h.Centro(1);
                return 2.0 * VizinhosDeOutros(h, favoDeOrigem!, toleraNucleo: false)
                    - 0.8 * Livres(h)
                    - 0.25 * Distancia(x, y, 0, 0);
            });
        }

        private int VizinhosDeOutros(Hex h, string favo, bool toleraNucleo = true) =>
            h.Vizinhos().Count(v => FavoDe(v) is { } f && f != favo && !(toleraNucleo && f == FavoDoNucleo));

        private int Livres(Hex h) => h.Vizinhos().Count(v => !_ocupadas.ContainsKey(v));

        private List<Hex> Celulas(string favo) => _ocupadas.Where(c => c.Value == favo).Select(c => c.Key).ToList();

        private List<Hex> LivresEmVolta(IEnumerable<Hex> celulas) =>
            celulas.SelectMany(c => c.Vizinhos()).Distinct().Where(h => !_ocupadas.ContainsKey(h)).ToList();

        private static (double X, double Y) Centroide(IReadOnlyCollection<Hex> celulas) =>
            (celulas.Average(c => c.Centro(1).X), celulas.Average(c => c.Centro(1).Y));

        private static double Distancia(double x1, double y1, double x2, double y2) =>
            Math.Sqrt((x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2));

        /// <summary>Menor nota; empate decidido pela posição (determinístico).</summary>
        private static Hex Melhor(List<Hex> candidatas, Func<Hex, double> nota) =>
            candidatas.OrderBy(h => Math.Round(nota(h), 6)).ThenBy(h => h.R).ThenBy(h => h.Q).First();
    }
}
