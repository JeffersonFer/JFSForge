namespace JFSForge.Core.Seguranca;

/// <summary>
/// Segundo ponto de verificação do trial, INDEPENDENTE do <c>ControleExpiracao.EstaValido()</c> do Revit
/// (Camada 6 — "não um só <c>EstaValido()</c>"). Mora no Core, que é ofuscado 100% + anti-tamper, então
/// quem quiser burlar o trial não pode só patchar um retorno no JFSForge.Revit.dll: tem que vencer também
/// este caminho, escondido no Core. A falha é discreta e uniforme (o chamador mostra o mesmo aviso de
/// "versão expirada", nunca "fraude").
/// </summary>
public static class VerificadorDeExpiracao
{
    /// <summary>
    /// <c>true</c> enquanto o instante atual não passou da data de expiração fixa do trial.
    /// Mesma regra de data da Camada 0, recalculada aqui de forma independente.
    /// </summary>
    public static bool TrialValido(DateTime agora, DateTime dataExpiracao) => agora <= dataExpiracao;
}
