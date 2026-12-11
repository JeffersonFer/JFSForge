using System.Globalization;

namespace JFSForge.Core.Niveis;

/// <summary>
/// Cores dos níveis, nesta ordem: a escolhida para o nível (guardada por cota); senão a próxima das cores
/// preferenciais, na ordem da lista (do nível mais alto para o mais baixo); acabadas as preferenciais, uma cor
/// aleatória — sorteada pela cota, então o mesmo nível tem sempre a mesma cor entre uma rodada e outra.
/// </summary>
public static class PaletaDeNiveis
{
    /// <summary>Cores preferenciais de fábrica (bem distintas entre si).</summary>
    public static readonly string[] Preferenciais =
    {
        "#E6194B", "#8000FF", "#FFBF00", "#A4A500", "#7FA300", "#7FBFFF", "#7F7F3F", "#FF8080",
        "#3CB44B", "#4363D8", "#F58231", "#911EB4", "#42D4F4", "#F032E6", "#BFEF45",
        "#469990", "#9A6324", "#FFE119", "#800000",
    };

    /// <summary>Cores de todos os níveis pela configuração (preferenciais, escolhidas e "não colorir").</summary>
    public static Dictionary<int, string> Resolver(IReadOnlyList<NivelAgrupado> niveis, ConfiguracaoDeNiveis config) =>
        Resolver(niveis, config.Cores, config.CoresPreferenciais, config.NaoColorir);

    /// <summary>
    /// Cor de cada nível: a escolhida; senão a próxima preferencial; acabadas, uma aleatória estável. Os níveis em
    /// <paramref name="naoColorir"/> ficam fora do resultado (filtro sem sobreposição, forma vazia na legenda) e não
    /// gastam preferencial.
    /// </summary>
    public static Dictionary<int, string> Resolver(IReadOnlyList<NivelAgrupado> niveis, IReadOnlyDictionary<string, string> escolhidas,
        IReadOnlyList<string>? preferenciais = null, IReadOnlyCollection<int>? naoColorir = null)
    {
        var lista = (preferenciais ?? Preferenciais).Where(EhCor).Select(cor => cor.ToUpperInvariant()).ToList();
        var cores = new Dictionary<int, string>();
        var proxima = 0;
        foreach (var nivel in niveis)
        {
            var cota = nivel.CotaMm;
            if (naoColorir != null && naoColorir.Contains(cota))
                continue;
            if (escolhidas.TryGetValue(Chave(cota), out var cor) && EhCor(cor))
                cores[cota] = cor.ToUpperInvariant();
            else
                cores[cota] = proxima < lista.Count ? lista[proxima++] : Aleatoria(cota);
        }
        return cores;
    }

    /// <summary>Chave da cor escolhida no dicionário guardado (a cota em mm, como texto).</summary>
    public static string Chave(int cotaMm) => cotaMm.ToString(CultureInfo.InvariantCulture);

    /// <summary>Cor "aleatória" estável: matiz sorteado pela cota, saturação e brilho médios (legível nas vistas).</summary>
    public static string Aleatoria(int cotaMm)
    {
        unchecked
        {
            var semente = (uint)cotaMm * 2654435761u; // hash de Knuth: cotas vizinhas caem em matizes distantes
            semente ^= semente >> 15;
            var matiz = semente % 360;
            var saturacao = 0.55 + (semente >> 9) % 30 / 100.0;
            var brilho = 0.45 + (semente >> 17) % 15 / 100.0;
            return DeHsl(matiz, saturacao, brilho);
        }
    }

    public static bool EhCor(string? texto) =>
        texto is { Length: 7 } && texto[0] == '#' && texto.Skip(1).All(Uri.IsHexDigit);

    public static (byte R, byte G, byte B) Componentes(string cor) =>
        (Convert.ToByte(cor.Substring(1, 2), 16), Convert.ToByte(cor.Substring(3, 2), 16), Convert.ToByte(cor.Substring(5, 2), 16));

    private static string DeHsl(double matiz, double saturacao, double brilho)
    {
        var c = (1 - Math.Abs(2 * brilho - 1)) * saturacao;
        var x = c * (1 - Math.Abs(matiz / 60 % 2 - 1));
        var m = brilho - c / 2;
        var (r, g, b) = matiz switch
        {
            < 60 => (c, x, 0.0),
            < 120 => (x, c, 0.0),
            < 180 => (0.0, c, x),
            < 240 => (0.0, x, c),
            < 300 => (x, 0.0, c),
            _ => (c, 0.0, x),
        };
        static int Canal(double valor) => (int)Math.Round(Math.Clamp(valor, 0, 1) * 255);
        return $"#{Canal(r + m):X2}{Canal(g + m):X2}{Canal(b + m):X2}";
    }
}
