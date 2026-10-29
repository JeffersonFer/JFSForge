using Autodesk.Revit.Attributes;
using Autodesk.Revit.UI;
using JFSForge.Revit.Application;
using System.Reflection;

namespace JFSForge.Revit.Commands
{
    [Transaction(TransactionMode.Manual)]
    public class NotasDaVersaoCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, Autodesk.Revit.DB.ElementSet elements)
        {
            //Controle de expiração
            if (!ControleExpiracao.EstaValido())
            {
                TaskDialog.Show("JFS Forge - Versão Expirada", ControleExpiracao.ObterMensagemExpiracao());
                return Result.Failed;
            }

            var versao = Assembly.GetExecutingAssembly().GetName().Version;
            var versaoFormatada = $"{versao.Major}.{versao.Minor}.{versao.Build}";

            TaskDialog.Show(
            "JFS Forge - Notas da Versão",
            $"Versão {versaoFormatada}\n\n" +
            "Novidades:\n" +
            "• Grautear pelo CAD: lê os blocos do Alvest importados no projeto e cria os grautes verticais nos septos correspondentes\n" +
            "• Reconhece os blocos P2015, P3515, P4015 e P5515, nas variações de um, dois e três furos grauteados\n" +
            "• Não duplica graute em septo que já tem\n" +
            "• Ao final, informa os pontos que não puderam ser grauteados, com as coordenadas, para conferência manual"
            );

            return Result.Succeeded;
        }
    }

}
