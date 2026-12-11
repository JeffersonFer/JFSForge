namespace JFSForge.Core.Seguranca;

/// <summary>
/// Quais travas estão ligadas neste build. Cada propriedade liga/desliga UMA coisa, de forma independente.
///
/// O Core não decide os valores: eles vêm do build (interruptores em <c>build/Seguranca.props</c>,
/// traduzidos pelo <c>PoliticaAtual</c> do Revit). Aqui é só o modelo, para as regras puras e os testes.
/// </summary>
/// <param name="DataFixa">Camada 0 — bloqueia depois da data fixa de expiração do trial.</param>
/// <param name="VerificacaoCore">Camada 6 — 2ª checagem da data, dentro do Core (ofuscado + anti-tamper).</param>
/// <param name="Redundancia">Camada 1 — bloqueia quando uma cópia do estado que existia foi apagada.</param>
/// <param name="Protecao">Camada 2 — estado cifrado (DPAPI) e selado (HMAC); desligado = texto puro.</param>
/// <param name="Impressao">Camada 3 — selo do estado amarrado a esta máquina (anti-copiar).</param>
/// <param name="Relogio">Camada 4 — bloqueia quando o relógio foi atrasado.</param>
/// <param name="HonrarLicenca">Camada 5 — uma licença assinada válida libera acima do trial.</param>
/// <param name="FimDeTeste">Ao vencer por data, dispara o ajudante que desinstala o plugin.</param>
/// <param name="Diagnostico">Mostra o código de suporte no aviso e registra o motivo do bloqueio em log local.</param>
public sealed record PoliticaDeSeguranca(
    bool DataFixa,
    bool VerificacaoCore,
    bool Redundancia,
    bool Protecao,
    bool Impressao,
    bool Relogio,
    bool HonrarLicenca,
    bool FimDeTeste,
    bool Diagnostico)
{
    /// <summary>Tudo ligado (o padrão do Release).</summary>
    public static PoliticaDeSeguranca TodasLigadas { get; } = new(true, true, true, true, true, true, true, true, true);

    /// <summary>Tudo desligado (nenhuma trava, sem licença, sem fim-de-teste, sem diagnóstico).</summary>
    public static PoliticaDeSeguranca TodasDesligadas { get; } = new(false, false, false, false, false, false, false, false, false);

    /// <summary>
    /// O estado guardado (as cópias redundantes) só é lido/gravado se alguma trava precisar dele:
    /// a Redundância (anti-apagar) ou o Relógio (a "última data vista" é a âncora anti-atraso).
    /// </summary>
    public bool UsaEstadoDeControle => Redundancia || Relogio;
}

/// <summary>
/// Parâmetros da Camada 4 (relógio). Um lugar só para todas as tolerâncias, todas em UTC.
/// </summary>
/// <param name="ToleranciaAncora">
/// Folga para a "última data vista" que o próprio plugin gravou (fonte confiável, selada). Absorve correções
/// de NTP e um relógio que estava adiantado e foi acertado, sem acusar atraso.
/// </param>
/// <param name="ToleranciaPisoSistema">
/// Folga para o piso vindo de datas de arquivos do sistema (fonte NÃO autenticada: qualquer programa pode
/// deixar um arquivo com data errada). Bem maior, para só pegar atraso grosseiro — o golpe real de "voltar o
/// relógio" é de dias/semanas.
/// </param>
/// <param name="TetoFuturo">
/// Datas de arquivo mais no futuro que isso são tratadas como corrompidas e ignoradas no piso do sistema.
/// </param>
public sealed record ParametrosDeRelogio(TimeSpan ToleranciaAncora, TimeSpan ToleranciaPisoSistema, TimeSpan TetoFuturo)
{
    /// <summary>Âncora: 2 h · piso do sistema: 48 h · teto de futuro: 30 dias.</summary>
    public static ParametrosDeRelogio Padrao { get; } =
        new(TimeSpan.FromHours(2), TimeSpan.FromHours(48), TimeSpan.FromDays(30));
}
