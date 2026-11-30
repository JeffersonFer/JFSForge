using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// Placeholder do botão "Editar Grupo" no painel Grupos. A lógica de edição de grupos será desenvolvida depois;
    /// por enquanto o botão só avisa que está em desenvolvimento.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    public class EditarGrupoCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            TaskDialog.Show("JFS Forge", "Edição de grupos: em desenvolvimento.");
            return Result.Succeeded;
        }
    }
}
