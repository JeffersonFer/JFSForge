namespace JFSForge.Core.Seguranca;

/// <summary>Por que o acesso foi bloqueado. <see cref="Nenhum"/> = liberado.</summary>
public enum MotivoDeBloqueio
{
    Nenhum = 0,

    /// <summary>Camada 0 — passou da data fixa de expiração.</summary>
    DataExpirada = 1,

    /// <summary>Camada 6 — a 2ª checagem de data (no Core) recusou.</summary>
    VerificacaoCore = 2,

    /// <summary>Camada 1 — uma cópia do estado que participava foi apagada (ou editada).</summary>
    CopiaApagada = 3,

    /// <summary>Camada 4 — relógio atrasado abaixo da última data vista ou do piso do sistema.</summary>
    RelogioAtrasado = 4,
}

/// <summary>O que uma trava respondeu: bloqueia (com motivo e um detalhe só para diagnóstico) ou não.</summary>
public readonly record struct ResultadoDaTrava(MotivoDeBloqueio Motivo, string? Detalhe = null)
{
    public static ResultadoDaTrava Ok => new(MotivoDeBloqueio.Nenhum);

    public static ResultadoDaTrava Bloqueia(MotivoDeBloqueio motivo, string? detalhe = null) => new(motivo, detalhe);

    public bool Bloqueou => Motivo != MotivoDeBloqueio.Nenhum;
}

/// <summary>
/// Uma trava na fila de verificação: se está ligada e como verificar. A verificação é preguiçosa — só roda se a
/// trava estiver ligada e todas as anteriores tiverem liberado.
/// </summary>
public readonly record struct Trava(bool Ligada, Func<ResultadoDaTrava> Verificar);

/// <summary>Veredito final do acesso.</summary>
/// <param name="Motivo"><see cref="MotivoDeBloqueio.Nenhum"/> quando liberado.</param>
/// <param name="PorLicenca">Liberado por licença válida (as travas do trial nem foram avaliadas).</param>
/// <param name="Detalhe">Detalhe técnico do bloqueio, só para o log de diagnóstico (nunca mostrado ao cliente).</param>
public readonly record struct Veredito(MotivoDeBloqueio Motivo, bool PorLicenca, string? Detalhe = null)
{
    public bool Liberado => Motivo == MotivoDeBloqueio.Nenhum;

    public static Veredito LiberadoPorLicenca => new(MotivoDeBloqueio.Nenhum, PorLicenca: true);

    public static Veredito LiberadoPeloTrial => new(MotivoDeBloqueio.Nenhum, PorLicenca: false);

    public static Veredito Bloqueado(MotivoDeBloqueio motivo, string? detalhe = null) => new(motivo, false, detalhe);
}

/// <summary>
/// A regra de acesso, pura e testável — o único lugar que decide se o plugin pode rodar:
/// <list type="number">
///   <item>licença honrada e válida → liberado (as travas do trial não se aplicam);</item>
///   <item>senão, as travas LIGADAS são avaliadas na ordem dada; a primeira que bloquear decide;</item>
///   <item>nenhuma bloqueou → liberado.</item>
/// </list>
/// Erro inesperado numa trava (ou na leitura da licença) NÃO bloqueia: o cliente legítimo nunca paga por um bug.
/// O teto duro continua sendo a data fixa, que é uma comparação simples que não lança.
/// </summary>
public static class AvaliadorDeAcesso
{
    public static Veredito Avaliar(bool honrarLicenca, Func<bool> licencaValida, IEnumerable<Trava> travasEmOrdem)
    {
        if (licencaValida is null) throw new ArgumentNullException(nameof(licencaValida));
        if (travasEmOrdem is null) throw new ArgumentNullException(nameof(travasEmOrdem));

        if (honrarLicenca && Seguro(licencaValida))
            return Veredito.LiberadoPorLicenca;

        foreach (var trava in travasEmOrdem)
        {
            if (!trava.Ligada || trava.Verificar is null)
                continue;

            ResultadoDaTrava resultado;
            try
            {
                resultado = trava.Verificar();
            }
            catch
            {
                continue; // abre em erro inesperado
            }

            if (resultado.Bloqueou)
                return Veredito.Bloqueado(resultado.Motivo, resultado.Detalhe);
        }

        return Veredito.LiberadoPeloTrial;
    }

    private static bool Seguro(Func<bool> f)
    {
        try { return f(); }
        catch { return false; }
    }
}
