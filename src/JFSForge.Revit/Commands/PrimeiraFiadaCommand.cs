using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Revit.Application;
using JFSForge.Revit.Services.PrimeiraFiada;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// 1ª Fiada, todas as paredes de uma vez: lê, calcula, mostra o relatório e lança os blocos (docs/primeira-fiada.md).
    /// Paredes que já têm blocos: pergunta Processar/Pular (D4) e, ao refazer, apaga só os blocos delas.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    internal class PrimeiraFiadaCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            if (!ControleExpiracao.EstaValido())
            {
                TaskDialog.Show("JFS Forge - Versão Expirada", ControleExpiracao.ObterMensagemExpiracao());
                return Result.Failed;
            }

            return LancamentoTodasJuntas.Executar(commandData.Application.ActiveUIDocument, incluirSegunda: false);
        }
    }
}
