using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Revit.Application;
using JFSForge.Revit.Services.PrimeiraFiada;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// 1ª Fiada pela parede inicial (D21): seleciona as paredes, clica a inicial, e a modulação espalha pelos encontros.
    /// Cada parede é lançada sozinha e vira restrição para a próxima. Lançamento direto (sem relatório).
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    internal class PrimeiraFiadaPelaParedeInicialCommand : IExternalCommand
    {
        private const string Titulo = "1ª Fiada pela parede inicial";

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            if (!ControleExpiracao.EstaValido())
            {
                TaskDialog.Show("JFS Forge - Versão Expirada", ControleExpiracao.ObterMensagemExpiracao());
                return Result.Failed;
            }

            return PrimeiraFiadaEmSequencia.Executar(commandData.Application.ActiveUIDocument, Titulo,
                OrdensDaPrimeiraFiada.PelaParedeInicial(Titulo), incluirSegunda: false);
        }
    }
}
