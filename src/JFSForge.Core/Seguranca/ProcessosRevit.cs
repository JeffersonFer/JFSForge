namespace JFSForge.Core.Seguranca;

/// <summary>
/// Regra pura (sem tocar o SO) para reconhecer um processo do Revit pelo nome.
/// O ajudante de fim-de-teste espera TODAS as instâncias do Revit fecharem antes de apagar as DLLs,
/// que ficam travadas enquanto qualquer Revit com o plugin estiver aberto.
/// </summary>
public static class ProcessosRevit
{
    /// <summary>Nome do processo como o Windows reporta (sem a extensão <c>.exe</c>).</summary>
    public const string NomeProcesso = "Revit";

    /// <summary>
    /// <c>true</c> se <paramref name="nomeProcesso"/> é o Revit (comparação sem caixa, aparando espaços
    /// e uma eventual extensão <c>.exe</c>). O lado do ajudante passa <c>Process.ProcessName</c>.
    /// </summary>
    public static bool EhRevit(string? nomeProcesso)
    {
        if (string.IsNullOrWhiteSpace(nomeProcesso))
            return false;

        var nome = nomeProcesso.Trim();
        if (nome.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            nome = nome[..^4];

        return nome.Equals(NomeProcesso, StringComparison.OrdinalIgnoreCase);
    }
}
