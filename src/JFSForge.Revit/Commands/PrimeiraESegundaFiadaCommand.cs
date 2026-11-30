using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Revit.Application;
using JFSForge.Revit.Services.PrimeiraFiada;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// 1ª + 2ª Fiada, todas as paredes de uma vez: lança a 1ª (com relatório) e, em seguida, a 2ª definitiva defasada
    /// sobre ela, num TransactionGroup (um Ctrl+Z desfaz tudo).
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    internal class PrimeiraESegundaFiadaCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            if (!ControleExpiracao.EstaValido())
            {
                TaskDialog.Show("JFS Forge - Versão Expirada", ControleExpiracao.ObterMensagemExpiracao());
                return Result.Failed;
            }

            return LancamentoTodasJuntas.Executar(commandData.Application.ActiveUIDocument, incluirSegunda: true);
        }
    }
}
