namespace JFSForge.Core.Niveis;

/// <summary>
/// Ordem dos filtros numa vista: os de nível no topo (prioridade sobre todos), na ordem dada, e os outros depois, na
/// ordem em que estavam. No Revit o filtro mais acima vence quando dois mexem no mesmo elemento.
/// </summary>
public static class OrdemDosFiltros
{
    public static List<T> ComOsDeNivelNoTopo<T>(IReadOnlyList<T> atuais, IReadOnlyList<T> deNivel) where T : notnull
    {
        var conjunto = new HashSet<T>(deNivel);
        return deNivel.Concat(atuais.Where(filtro => !conjunto.Contains(filtro))).ToList();
    }

    /// <summary>Já estão no topo (na ordem dada)? Então não precisa mexer na vista.</summary>
    public static bool JaEstaoNoTopo<T>(IReadOnlyList<T> atuais, IReadOnlyList<T> deNivel) where T : notnull =>
        atuais.Count >= deNivel.Count && atuais.Take(deNivel.Count).SequenceEqual(deNivel);
}
