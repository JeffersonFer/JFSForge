using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Revit.Application;
using JFSForge.Revit.Services.PrimeiraFiada;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// 1ª + 2ª Fiada pela ordem: o usuário clica as paredes na ordem; lança a 1ª parede por parede e, em seguida, a 2ª
    /// definitiva defasada sobre ela. Lançamento direto (sem relatório); um Ctrl+Z desfaz tudo.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    internal class PrimeiraESegundaFiadaPelaOrdemCommand : IExternalCommand
    {
        private const string Titulo = "1ª + 2ª Fiada pela ordem";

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
                OrdensDaPrimeiraFiada.PelaOrdem(Titulo), incluirSegunda: true);
        }
    }
}
