namespace JFSForge.Core.Niveis;

/// <summary>Elementos que a ferramenta de níveis lê.</summary>
public enum CategoriaDoNivel
{
    Piso,
    Viga,
}

/// <summary>De onde a cota de topo é medida (mesmas opções da "Origem da elevação" da cota de nível do Revit).</summary>
public enum ReferenciaDeCota
{
    PontoBase,
    PontoDeLevantamento,
    OrigemInterna,
}

/// <summary>Topo de um piso ou viga, já medido a partir da referência escolhida.</summary>
/// <param name="AreaEmPlanta">Tamanho em planta (mm²): o maior de cada nível vira o representante que recebe a cota.</param>
public sealed record TopoDeElemento(long Id, CategoriaDoNivel Categoria, double TopoMm, double AreaEmPlanta);

/// <summary>Um nível: todos os pisos e vigas cujo topo, arredondado pela precisão, cai na mesma cota.</summary>
public sealed class NivelAgrupado
{
    public NivelAgrupado(int cotaMm, IReadOnlyList<TopoDeElemento> elementos)
    {
        CotaMm = cotaMm;
        Elementos = elementos;
    }

    public int CotaMm { get; }

    public IReadOnlyList<TopoDeElemento> Elementos { get; }

    /// <summary>"+3,000": como a cota aparece na legenda, na janela e no nome do filtro.</summary>
    public string Rotulo => AgrupadorDeNiveis.Formatar(CotaMm);

    /// <summary>"JFS Nível +3,000": nome do filtro e do tipo de região do nível.</summary>
    public string Nome => AgrupadorDeNiveis.Nome(CotaMm);

    public int Quantos(CategoriaDoNivel categoria) => Elementos.Count(elemento => elemento.Categoria == categoria);

    /// <summary>O maior elemento da categoria neste nível (o que recebe a cota), ou null se não há.</summary>
    public TopoDeElemento? Representante(CategoriaDoNivel categoria) =>
        Elementos.Where(elemento => elemento.Categoria == categoria)
            .OrderByDescending(elemento => elemento.AreaEmPlanta)
            .ThenBy(elemento => elemento.Id)
            .FirstOrDefault();
}
