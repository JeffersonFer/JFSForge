using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using JFSForge.Revit.Application;
using JFSForge.Revit.Services;

namespace JFSForge.Revit.Commands
{
    [Transaction(TransactionMode.Manual)]
    public class InspecionarBlocosDxfCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            try
            {
                if (!ControleExpiracao.EstaValido())
                {
                    TaskDialog.Show("JFS Forge - Versão Expirada", ControleExpiracao.ObterMensagemExpiracao());
                    return Result.Failed;
                }

                var uidoc = commandData.Application.ActiveUIDocument;
                var doc = uidoc.Document;

                var referencia = uidoc.Selection.PickObject(
                    ObjectType.Element,
                    new FiltroDeImport(),
                    "Selecione o CAD importado");

                if (doc.GetElement(referencia) is not ImportInstance import)
                {
                    TaskDialog.Show("Blocos do CAD", "O elemento selecionado não é um CAD importado.");
                    return Result.Cancelled;
                }

                var resumo = LeitorDeBlocosDxf.Executar(doc, import);

                var dialogo = new TaskDialog("Blocos do CAD")
                {
                    MainInstruction = $"{resumo.Blocos.Count} instância(s) de bloco",
                    MainContent = resumo.ParaTexto(),
                    CommonButtons = TaskDialogCommonButtons.Ok
                };

                dialogo.Show();
                return Result.Succeeded;
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                return Result.Cancelled;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                TaskDialog.Show("JFS Forge - Erro", $"Não foi possível ler os blocos:\n{ex.Message}");
                return Result.Failed;
            }
        }

        private class FiltroDeImport : ISelectionFilter
        {
            public bool AllowElement(Element elem) => elem is ImportInstance;
            public bool AllowReference(Reference reference, XYZ position) => true;
        }
    }
}