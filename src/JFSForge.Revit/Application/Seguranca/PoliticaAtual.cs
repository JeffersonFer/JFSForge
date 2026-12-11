using JFSForge.Core.Seguranca;

namespace JFSForge.Revit.Application.Seguranca;

/// <summary>
/// A política de segurança DESTE build. É o ÚNICO arquivo do projeto com <c>#if</c> de segurança: ele só traduz
/// os símbolos definidos pelos interruptores de <c>build/Seguranca.props</c> num <see cref="PoliticaDeSeguranca"/>.
///
/// Para ligar/desligar uma trava NÃO edite este arquivo: mude o interruptor em <c>build/Seguranca.props</c>
/// (vale para todo build) ou passe na linha de comando, ex.: <c>dotnet build … -p:TravaRelogio=false</c>.
/// </summary>
internal static class PoliticaAtual
{
#if TRAVA_DATA_FIXA
    private const bool DataFixa = true;
#else
    private const bool DataFixa = false;
#endif

#if TRAVA_VERIFICACAO_CORE
    private const bool VerificacaoCore = true;
#else
    private const bool VerificacaoCore = false;
#endif

#if TRAVA_REDUNDANCIA
    private const bool Redundancia = true;
#else
    private const bool Redundancia = false;
#endif

#if TRAVA_PROTECAO
    private const bool Protecao = true;
#else
    private const bool Protecao = false;
#endif

#if TRAVA_IMPRESSAO
    private const bool Impressao = true;
#else
    private const bool Impressao = false;
#endif

#if TRAVA_RELOGIO
    private const bool Relogio = true;
#else
    private const bool Relogio = false;
#endif

#if HONRAR_LICENCA
    private const bool HonrarLicenca = true;
#else
    private const bool HonrarLicenca = false;
#endif

#if FIM_DE_TESTE
    private const bool FimDeTeste = true;
#else
    private const bool FimDeTeste = false;
#endif

#if DIAGNOSTICO_SEGURANCA
    private const bool Diagnostico = true;
#else
    private const bool Diagnostico = false;
#endif

    /// <summary>Os interruptores deste build.</summary>
    public static readonly PoliticaDeSeguranca Valor = new(
        DataFixa: DataFixa,
        VerificacaoCore: VerificacaoCore,
        Redundancia: Redundancia,
        Protecao: Protecao,
        Impressao: Impressao,
        Relogio: Relogio,
        HonrarLicenca: HonrarLicenca,
        FimDeTeste: FimDeTeste,
        Diagnostico: Diagnostico);
}
