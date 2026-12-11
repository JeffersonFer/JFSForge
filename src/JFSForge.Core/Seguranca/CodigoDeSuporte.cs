namespace JFSForge.Core.Seguranca;

/// <summary>
/// Código curto mostrado no aviso de bloqueio para o autor saber qual trava disparou, sem dizer ao cliente
/// qual camada foi (a mensagem é a mesma para todas). Tabela — SÓ para o autor:
/// <code>
///   JF-10  Camada 0  data fixa vencida (fim normal do trial)
///   JF-20  Camada 6  2ª checagem de data no Core recusou
///   JF-31  Camada 1  cópia do estado apagada/editada
///   JF-41  Camada 4  relógio atrasado
///   JF-00  (não deveria aparecer: bloqueio sem motivo)
/// </code>
/// Os códigos são estáveis: não renumere (o autor pode ter registros antigos com eles).
/// </summary>
public static class CodigoDeSuporte
{
    public static string De(MotivoDeBloqueio motivo) => motivo switch
    {
        MotivoDeBloqueio.DataExpirada => "JF-10",
        MotivoDeBloqueio.VerificacaoCore => "JF-20",
        MotivoDeBloqueio.CopiaApagada => "JF-31",
        MotivoDeBloqueio.RelogioAtrasado => "JF-41",
        _ => "JF-00",
    };
}
