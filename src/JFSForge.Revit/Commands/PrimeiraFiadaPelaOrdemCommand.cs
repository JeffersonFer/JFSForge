using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Revit.Application;
using JFSForge.Revit.Services.PrimeiraFiada;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// 1ª Fiada pela ordem (D21): o usuário clica as paredes na ordem em que devem ser moduladas (ficam azuis); cada uma é
    /// lançada sozinha e vira restrição para a próxima. Lançamento direto (sem relatório).
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    internal class PrimeiraFiadaPelaOrdemCommand : IExternalCommand
    {
        private const string Titulo = "1ª Fiada pela ordem";

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            if (!ControleExpiracao.EstaValido())
            {
                TaskDialog.Show("JFS Forge - Versão Expirada", ControleExpiracao.ObterMensagemExpiracao());
                return Result.Failed;
            }

            var documentoDaInterface = commandData.Application.ActiveUIDocument;

            // A ordem vem só dos cliques: a seleção atual não entra (e esconderia as cores).
            documentoDaInterface.Selection.SetElementIds(new List<ElementId>());

            return PrimeiraFiadaEmSequencia.Executar(documentoDaInterface, Titulo,
                OrdensDaPrimeiraFiada.PelaOrdem(Titulo), incluirSegunda: false);
        }
    }
}
