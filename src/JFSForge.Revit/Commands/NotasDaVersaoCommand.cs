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
                 "• Barra Entre Blocos: cria uma barra de aço horizontal selecionando a parede e dois blocos das pontas\n" +
                 "• A barra cobre todos os blocos do trecho, fica centralizada e marca as canaletas dos blocos que não estão em grupo\n" +
                 "• Ao final, você escolhe se a barra recebe dobras nas pontas" +
                 "\n\nEsta versão é válida até 31/12/2027."
            );

            return Result.Succeeded;
        }
    }

}
