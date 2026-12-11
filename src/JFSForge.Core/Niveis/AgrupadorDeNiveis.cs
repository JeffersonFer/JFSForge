using System.Globalization;

namespace JFSForge.Core.Niveis;

/// <summary>
/// Junta pisos e vigas por cota de topo. A precisão (mm) é o passo do arredondamento: com 10 mm, topos a 2.996 e
/// 3.004 viram o mesmo nível +3,000. O valor arredondado é o que vai no parâmetro e no filtro.
/// </summary>
public static class AgrupadorDeNiveis
{
    /// <summary>Começo do nome dos filtros e tipos de região que a ferramenta cria (e reconhece como seus).</summary>
    public const string PrefixoDosNomes = "JFS Nível ";

    public const int PrecisaoPadrao = 10;

    public static readonly int[] PrecisoesAceitas = { 1, 5, PrecisaoPadrao };

    private static readonly CultureInfo Brasil = CultureInfo.GetCultureInfo("pt-BR");

    public static int PrecisaoValida(int precisaoMm) => PrecisoesAceitas.Contains(precisaoMm) ? precisaoMm : PrecisaoPadrao;

    public static int Arredondar(double topoMm, int precisaoMm)
    {
        var passo = PrecisaoValida(precisaoMm);
        return (int)Math.Round(topoMm / passo, MidpointRounding.AwayFromZero) * passo;
    }

    /// <summary>Níveis do mais alto para o mais baixo.</summary>
    public static IReadOnlyList<NivelAgrupado> Agrupar(IEnumerable<TopoDeElemento> topos, int precisaoMm) =>
        topos.GroupBy(topo => Arredondar(topo.TopoMm, precisaoMm))
            .OrderByDescending(grupo => grupo.Key)
            .Select(grupo => new NivelAgrupado(grupo.Key, grupo.ToList()))
            .ToList();

    /// <summary>Cota em metros, sempre com três casas: +3,000 · -0,150 · ±0,000.</summary>
    public static string Formatar(int cotaMm)
    {
        var sinal = cotaMm switch { > 0 => "+", < 0 => "-", _ => "±" };
        return sinal + Math.Abs(cotaMm / 1000.0).ToString("F3", Brasil);
    }

    /// <summary>"JFS Nível +3,000".</summary>
    public static string Nome(int cotaMm) => PrefixoDosNomes + Formatar(cotaMm);
}
