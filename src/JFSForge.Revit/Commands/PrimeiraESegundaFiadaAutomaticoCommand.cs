using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Revit.Application;
using JFSForge.Revit.Services.PrimeiraFiada;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// 1ª + 2ª automático: grupos mais numerosos primeiro, cada parede seguindo os blocos que já estão em volta dela e das
    /// cópias do grupo, com a replicação na hora (<see cref="LancamentoAutomatico"/>). Um Ctrl+Z desfaz tudo.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    internal class PrimeiraESegundaFiadaAutomaticoCommand : IExternalCommand
    {
        private const string Titulo = "1ª + 2ª automático";

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            if (!ControleExpiracao.EstaValido())
            {
                TaskDialog.Show("JFS Forge - Versão Expirada", ControleExpiracao.ObterMensagemExpiracao());
                return Result.Failed;
            }

            return LancamentoAutomatico.Executar(commandData.Application.ActiveUIDocument, Titulo);
        }
    }
}
