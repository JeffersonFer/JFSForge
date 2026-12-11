namespace JFSForge.Core.Seguranca;

/// <summary>
/// Decide se o pacote de fim-de-teste deve disparar a auto-remoção (desinstalação).
///
/// Política (crítica): dispara SOMENTE na expiração genuína da data fixa (Camada 0) e
/// quando NÃO há licença válida. NUNCA dispara por suspeita de fraude (relógio atrasado,
/// cópia apagada, selo adulterado) — um falso-positivo apagaria o plugin de um cliente
/// legítimo. Por isso a decisão olha só <c>agora &gt; dataExpiracao</c>, e não o
/// <c>ControleExpiracao.EstaValido()</c> cheio (que também recusa quando o relógio foi atrasado).
///
/// Lógica pura e testável; o lado que mexe em disco/processos fica no Revit/ajudante.
/// </summary>
public static class DecisorDeRemocao
{
    /// <summary>
    /// <c>true</c> só quando não há licença válida e o instante já passou da data de expiração fixa.
    /// </summary>
    public static bool DeveRemover(DateTime agora, DateTime dataExpiracao, bool licencaAutoriza)
    {
        if (licencaAutoriza)
            return false;

        return agora > dataExpiracao;
    }
}
