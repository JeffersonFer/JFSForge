using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Revit.Application;
using JFSForge.Revit.Services.PrimeiraFiada;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// 1ª + 2ª Fiada pela parede inicial: lança a 1ª parede por parede (como o botão só-1ª) e, em seguida, a 2ª definitiva
    /// defasada sobre ela. Lançamento direto (sem relatório); um Ctrl+Z desfaz tudo.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    internal class PrimeiraESegundaFiadaPelaParedeInicialCommand : IExternalCommand
    {
        private const string Titulo = "1ª + 2ª Fiada pela parede inicial";

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            if (!ControleExpiracao.EstaValido())
            {
                TaskDialog.Show("JFS Forge - Versão Expirada", ControleExpiracao.ObterMensagemExpiracao());
                return Result.Failed;
            }

            return PrimeiraFiadaEmSequencia.Executar(commandData.Application.ActiveUIDocument, Titulo,
                OrdensDaPrimeiraFiada.PelaParedeInicial(Titulo), incluirSegunda: true);
        }
    }
}
