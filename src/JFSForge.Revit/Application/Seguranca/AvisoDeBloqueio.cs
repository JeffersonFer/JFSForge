using Autodesk.Revit.UI;
using JFSForge.Core.Seguranca;

namespace JFSForge.Revit.Application.Seguranca;

/// <summary>
/// O único aviso de bloqueio. A mensagem é a MESMA para qualquer trava (o cliente nunca sabe qual camada foi);
/// com o diagnóstico ligado, um código curto no rodapé diz ao autor qual trava disparou (tabela em
/// <see cref="CodigoDeSuporte"/>).
/// </summary>
internal static class AvisoDeBloqueio
{
    public const string Titulo = "JFS Forge - Versão Expirada";

    public static void Mostrar(MotivoDeBloqueio motivo)
    {
        var mensagem = ControleExpiracao.ObterMensagemExpiracao();
        if (PoliticaAtual.Valor.Diagnostico)
            mensagem += $"\n\nCódigo de suporte: {CodigoDeSuporte.De(motivo)}";

        TaskDialog.Show(Titulo, mensagem);
    }
}
