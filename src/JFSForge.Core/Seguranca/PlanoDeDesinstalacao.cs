namespace JFSForge.Core.Seguranca;

/// <summary>Um alvo da remoção: o caminho e se é diretório (apagado recursivamente) ou arquivo.</summary>
public readonly record struct AlvoDeRemocao(string Caminho, bool EhDiretorio);

/// <summary>
/// Monta, de forma pura e testável, a lista ordenada do que o ajudante de fim-de-teste deve apagar,
/// espelhando o layout do instalador (ver JFSForge.iss):
///   - manifestos <c>.addin</c>: Revit &lt; 2027 em <c>{ProgramData}\Autodesk\Revit\Addins\{ano}</c>;
///     Revit &gt;= 2027 em <c>{ProgramFiles}\Autodesk\Revit\Addins\{ano}</c> (mudança de segurança do Revit 2027);
///   - DLLs por ano em <c>{ProgramData}\JFSForge\DLLs\{ano}</c>;
///   - por fim a pasta raiz <c>{ProgramData}\JFSForge</c> (estado da segurança, licença e as DLLs).
///
/// Ordem: primeiro os <c>.addin</c> (assim o plugin para de carregar), depois as DLLs por ano, por último a raiz.
/// Apagar um caminho que não existe é no-op no lado do ajudante — então incluir os três anos é seguro.
/// </summary>
public static class PlanoDeDesinstalacao
{
    /// <summary>Ano a partir do qual o manifesto <c>.addin</c> fica em Program Files, não em ProgramData.</summary>
    public const int PrimeiroAnoEmProgramFiles = 2027;

    public static IReadOnlyList<AlvoDeRemocao> Construir(string programData, string programFiles, IEnumerable<int> anos)
    {
        if (string.IsNullOrWhiteSpace(programData)) throw new ArgumentException("programData vazio", nameof(programData));
        if (string.IsNullOrWhiteSpace(programFiles)) throw new ArgumentException("programFiles vazio", nameof(programFiles));

        var listaAnos = (anos ?? throw new ArgumentNullException(nameof(anos))).ToList();
        var alvos = new List<AlvoDeRemocao>();

        // 1) Manifestos .addin (arquivos) — paran de carregar o plugin.
        foreach (var ano in listaAnos)
        {
            var raiz = ano >= PrimeiroAnoEmProgramFiles ? programFiles : programData;
            var caminho = Path.Combine(raiz, "Autodesk", "Revit", "Addins", ano.ToString(), $"JFSForge.{ano}.addin");
            alvos.Add(new AlvoDeRemocao(caminho, EhDiretorio: false));
        }

        // 2) DLLs por ano (diretórios).
        foreach (var ano in listaAnos)
            alvos.Add(new AlvoDeRemocao(Path.Combine(programData, "JFSForge", "DLLs", ano.ToString()), EhDiretorio: true));

        // 3) Raiz do plugin (estado, licença, DLLs) — por último.
        alvos.Add(new AlvoDeRemocao(Path.Combine(programData, "JFSForge"), EhDiretorio: true));

        return alvos;
    }
}
