using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Revit.Services.ArmadorDeParedes;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// "Aço Horizontal Seleção": pede as paredes (ou usa as que já estão selecionadas) e abre a janela do Armador só com
    /// os casos delas. Os casos são os do Geral (mesmas cintas e vergas), recortados nas paredes escolhidas; processar
    /// arma só essas paredes. Se a janela já está aberta, só a traz de volta.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    public class ArmadorDeParedesSelecao : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            if (commandData.Application.ActiveUIDocument == null)
            {
                message = "Abra um projeto para usar o Armador de Paredes.";
                return Result.Failed;
            }

            return ArmadorDeParedes.Abrir(commandData, ref message, uidoc => SelecaoDeParedes.Pedir(uidoc, "armar"));
        }
    }
}
