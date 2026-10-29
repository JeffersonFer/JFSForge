using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using JFSForge.Revit.Application;
using JFSForge.Revit.Services;

namespace JFSForge.Revit.Commands
{
    [Transaction(TransactionMode.Manual)]
    public class MarcarPontosDoCadCommand : IExternalCommand
    {
        private const string NomeDoBloco = "P4015G";
        private const double DeslocamentoDoGrauteCm = 10.0;
        private const string NomeDaFamilia = "GRAUTE VERTICAL 2 BARRAS";
        private const string TypeCommentsBloco = "Bloco";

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

                var referenciaDoCad = uidoc.Selection.PickObject(
                    ObjectType.Element, new FiltroDeImport(), "Selecione o CAD importado");

                if (doc.GetElement(referenciaDoCad) is not ImportInstance import)
                    return Result.Cancelled;

                var referenciaDoBase = uidoc.Selection.PickObject(
                    ObjectType.Element, new FiltroDeBloco(doc), "Selecione um bloco base (define a cota Z)");

                if (doc.GetElement(referenciaDoBase) is not FamilyInstance blocoBase
                    || blocoBase.Location is not LocationPoint pontoBase)
                {
                    TaskDialog.Show("Marcar pontos", "O bloco base não tem ponto de localização.");
                    return Result.Cancelled;
                }

                var cotaZ = pontoBase.Point.Z;

                var simbolo = new FilteredElementCollector(doc)
                    .OfClass(typeof(FamilySymbol))
                    .OfCategory(BuiltInCategory.OST_GenericModel)
                    .Cast<FamilySymbol>()
                    .FirstOrDefault(fs => fs.FamilyName == NomeDaFamilia);

                if (simbolo == null)
                {
                    TaskDialog.Show("Marcar pontos", $"Família '{NomeDaFamilia}' não encontrada no projeto.");
                    return Result.Failed;
                }

                var blocosDoCad = LeitorDeBlocosDxf.Executar(doc, import).Blocos
                    .Where(b => b.Nome.Equals(NomeDoBloco, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                // Remove duplicatas: a mesma posição aparece repetida na leitura.
                var distintos = blocosDoCad
                    .GroupBy(b => $"{b.Posicao.X:F4}|{b.Posicao.Y:F4}|{b.RotacaoGraus:F1}")
                    .Select(g => g.First())
                    .ToList();

                var deslocamento = UnitUtils.ConvertToInternalUnits(DeslocamentoDoGrauteCm, UnitTypeId.Centimeters);
                var criados = 0;

                using (var transacao = new Transaction(doc, "Marcar pontos do CAD"))
                {
                    transacao.Start();

                    if (!simbolo.IsActive)
                    {
                        simbolo.Activate();
                        doc.Regenerate();
                    }

                    foreach (var bloco in distintos)
                    {
                        var origem = new XYZ(bloco.Posicao.X, bloco.Posicao.Y, cotaZ);
                        var deslocado = origem + bloco.EixoX.Normalize() * deslocamento;

                        Marcar(doc, simbolo, origem, $"CAD-ORIGEM rot {bloco.RotacaoGraus:F0}");
                        Marcar(doc, simbolo, deslocado, $"CAD-DESLOCADO rot {bloco.RotacaoGraus:F0}");

                        criados += 2;
                    }

                    transacao.Commit();
                }

                TaskDialog.Show(
                    "Marcar pontos do CAD",
                    $"Bloco: {NomeDoBloco}\n" +
                    $"Instâncias lidas: {blocosDoCad.Count}\n" +
                    $"Posições distintas: {distintos.Count}\n" +
                    $"Marcadores criados: {criados}\n\n" +
                    "Os Comentários dizem se o marcador é a origem do bloco do CAD\n" +
                    "ou o ponto deslocado. Use Ctrl+Z para desfazer.");

                return Result.Succeeded;
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                return Result.Cancelled;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                TaskDialog.Show("JFS Forge - Erro", ex.Message);
                return Result.Failed;
            }
        }

        private static void Marcar(Document doc, FamilySymbol simbolo, XYZ ponto, string comentario)
        {
            var instancia = doc.Create.NewFamilyInstance(ponto, simbolo, StructuralType.NonStructural);

            instancia.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS)?.Set(comentario);
        }

        private class FiltroDeImport : ISelectionFilter
        {
            public bool AllowElement(Element elem) => elem is ImportInstance;
            public bool AllowReference(Reference reference, XYZ position) => true;
        }

        private class FiltroDeBloco : ISelectionFilter
        {
            private readonly Document _doc;

            public FiltroDeBloco(Document doc) => _doc = doc;

            public bool AllowElement(Element elem)
            {
                if (elem is not FamilyInstance)
                    return false;

                var tipo = _doc.GetElement(elem.GetTypeId()) as ElementType;

                return tipo?.get_Parameter(BuiltInParameter.ALL_MODEL_TYPE_COMMENTS)?.AsString() == TypeCommentsBloco;
            }

            public bool AllowReference(Reference reference, XYZ position) => true;
        }
    }
}