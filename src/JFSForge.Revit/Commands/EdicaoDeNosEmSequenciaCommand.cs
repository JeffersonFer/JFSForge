using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Revit.Services.PrimeiraFiada;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// Edição de nós em sequência (D23): clica várias paredes até o Esc (ficam azuis); os nós entre cada parede e a
    /// seguinte — e os que fecham entre as clicadas — têm a amarração invertida, um atrás do outro, com zoom e pausa como
    /// na Edição de nós.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    internal class EdicaoDeNosEmSequenciaCommand : IExternalCommand
    {
        private const string Titulo = "Edição de nós em sequência";

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
            => EdicaoDeNosCommand.Executar(commandData, Titulo, ParedesEmSequencia.EscolherEmOrdem);
    }
}
