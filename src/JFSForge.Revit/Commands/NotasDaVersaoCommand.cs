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
                 "• Lançamento reorganizado em botões: 1ª+2ª, só 1ª e só 2ª — cada um pela parede inicial, pela ordem ou todas juntas\n" +
                 "• Nova janela Acompanhar: quantitativo de blocos do modelo ao longo do tempo\n" +
                 "• Blocos em uso por peça, separados entre nós e pontas soltas (nas configurações)\n" +
                 "• Substituições revisáveis ao final do lançamento: 34+19 vira 54 e 39+19 vira 54+4\n" +
                 "• Correção: paredes desenhadas pela face agora lançam e limpam corretamente\n" +
                 "• Aplicador de tags com botão Ligar/Desligar todas" +
                 $"\n\nEsta versão é válida até {ControleExpiracao.DataExpiracao:dd/MM/yyyy}."
            );

            return Result.Succeeded;
        }
    }

}
