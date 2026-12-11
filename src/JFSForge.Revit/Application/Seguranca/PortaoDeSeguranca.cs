using JFSForge.Core.Seguranca;

namespace JFSForge.Revit.Application.Seguranca;

/// <summary>
/// O ÚNICO portão de segurança do plugin. Ninguém fora daqui conhece as camadas:
/// <list type="bullet">
///   <item><c>App.OnStartup</c> chama <see cref="AvaliarInicio"/>;</item>
///   <item>os comandos chamam <c>ControleExpiracao.EstaValido()</c>, que é fachada de <see cref="AcessoLiberado"/>;</item>
///   <item><c>App.OnShutdown</c> chama <see cref="AoEncerrar"/>.</item>
/// </list>
///
/// O veredito é calculado UMA vez por sessão do Revit (na abertura) e reaproveitado pelos comandos: a sessão aberta
/// antes de vencer roda normal até fechar, e os comandos respeitam a licença sem fazer I/O.
///
/// Quais travas rodam vem de <see cref="PoliticaAtual"/> (interruptores em <c>build/Seguranca.props</c>); a regra de
/// decisão é pura, no Core (<see cref="AvaliadorDeAcesso"/>).
/// </summary>
internal static class PortaoDeSeguranca
{
    private static readonly object Sincronia = new();
    private static Veredito? _vereditoDaSessao;
    private static bool? _licencaDaSessao;

    private static PoliticaDeSeguranca Politica => PoliticaAtual.Valor;

    /// <summary>
    /// Abertura do Revit: avalia o acesso. Se bloquear, dispara o fim-de-teste (quando ligado — só remove de fato se a
    /// DATA venceu), mostra o aviso e devolve <c>false</c> (o <c>OnStartup</c> deve retornar <c>Result.Failed</c>).
    /// </summary>
    public static bool AvaliarInicio()
    {
        var veredito = VereditoDaSessao();
        if (veredito.Liberado)
            return true;

        DispararFimDeTesteSeLigado();
        AvisoDeBloqueio.Mostrar(veredito.Motivo);
        return false;
    }

    /// <summary>Comandos e janelas: o acesso desta sessão está liberado? (sem I/O depois da abertura).</summary>
    public static bool AcessoLiberado() => VereditoDaSessao().Liberado;

    /// <summary>Fechamento do Revit: a última sessão rodou normal; se a data venceu, dispara o fim-de-teste.</summary>
    public static void AoEncerrar() => DispararFimDeTesteSeLigado();

    private static Veredito VereditoDaSessao()
    {
        lock (Sincronia)
        {
            if (_vereditoDaSessao is null)
            {
                _vereditoDaSessao = Avaliar();
                DiagnosticoDeSeguranca.Registrar(_vereditoDaSessao.Value);
            }

            return _vereditoDaSessao.Value;
        }
    }

    private static Veredito Avaliar()
    {
        var politica = Politica;

        // Ordem = ordem de avaliação. A data vem primeiro: o fim normal do trial sempre aparece como JF-10.
        return AvaliadorDeAcesso.Avaliar(politica.HonrarLicenca, LicencaValida, new[]
        {
            new Trava(politica.DataFixa, VerificarDataFixa),                                // Camada 0
            new Trava(politica.VerificacaoCore, VerificarNoCore),                           // Camada 6
            new Trava(politica.UsaEstadoDeControle,                                         // Camadas 1-4
                () => new GuardiaoDeControle(politica, ParametrosDeRelogio.Padrao).Verificar()),
        });
    }

    private static ResultadoDaTrava VerificarDataFixa() =>
        DateTime.Now > ControleExpiracao.DataExpiracao
            ? ResultadoDaTrava.Bloqueia(MotivoDeBloqueio.DataExpirada, $"venceu em {ControleExpiracao.DataExpiracao:yyyy-MM-dd HH:mm:ss}")
            : ResultadoDaTrava.Ok;

    private static ResultadoDaTrava VerificarNoCore() =>
        VerificadorDeExpiracao.TrialValido(DateTime.Now, ControleExpiracao.DataExpiracao)
            ? ResultadoDaTrava.Ok
            : ResultadoDaTrava.Bloqueia(MotivoDeBloqueio.VerificacaoCore);

    /// <summary>Licença lida uma vez por sessão; sempre <c>false</c> se o build não honra licença.</summary>
    private static bool LicencaValida()
    {
        if (!Politica.HonrarLicenca)
            return false;

        lock (Sincronia)
        {
            _licencaDaSessao ??= GuardiaoDeLicenca.Autoriza();
            return _licencaDaSessao.Value;
        }
    }

    private static void DispararFimDeTesteSeLigado()
    {
        if (Politica.FimDeTeste)
            GuardiaoDeFimDeTeste.DispararSeExpirado(LicencaValida());
    }
}
