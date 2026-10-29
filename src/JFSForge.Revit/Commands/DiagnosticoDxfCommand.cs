using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using JFSForge.Revit.Application;
using JFSForge.Revit.Services;

namespace JFSForge.Revit.Commands
{
    [Transaction(TransactionMode.Manual)]
    public class DiagnosticoGrauteDxfCommand : IExternalCommand
    {
        // ===== Primeira regra. As demais entram aqui conforme forem levantadas. =====
        private const string NomeDoBloco = "P4015G";
        private const double DeslocamentoDoGrauteCm = 10.0;   // no eixo X local do bloco

        // ===== Tolerâncias =====
        private const double ToleranciaBuscaCm = 7.0;
        private const double ToleranciaZCm = 2.0;

        private const string TypeCommentsBloco = "Bloco";
        private const int MaximoDeExemplos = 10;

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

                // 1. O CAD de onde vêm os blocos de cálculo.
                var referenciaDoCad = uidoc.Selection.PickObject(
                    ObjectType.Element, new FiltroDeImport(), "Selecione o CAD importado");

                if (doc.GetElement(referenciaDoCad) is not ImportInstance import)
                    return Result.Cancelled;

                // 2. O bloco base define a cota Z dos blocos do projeto a considerar.
                var referenciaDoBase = uidoc.Selection.PickObject(
                    ObjectType.Element, new FiltroDeBloco(doc), "Selecione um bloco base (define o nível)");

                if (doc.GetElement(referenciaDoBase) is not FamilyInstance blocoBase
                    || blocoBase.Location is not LocationPoint pontoBase)
                {
                    TaskDialog.Show("Diagnóstico", "O bloco base não tem ponto de localização.");
                    return Result.Cancelled;
                }

                var cotaZ = pontoBase.Point.Z;

                var blocosDoProjeto = ColetarBlocosDoProjeto(doc, cotaZ);
                var blocosDoCad = LeitorDeBlocosDxf.Executar(doc, import).Blocos
                    .Where(b => b.Nome.Equals(NomeDoBloco, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                var texto = Comparar(blocosDoCad, blocosDoProjeto, cotaZ);

                TaskDialog.Show("Diagnóstico - Graute pelo CAD", texto);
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

        private List<FamilyInstance> ColetarBlocosDoProjeto(Document doc, double cotaZ)
        {
            var toleranciaZ = UnitUtils.ConvertToInternalUnits(ToleranciaZCm, UnitTypeId.Centimeters);

            return new FilteredElementCollector(doc)
                .OfCategory(BuiltInCategory.OST_GenericModel)
                .WhereElementIsNotElementType()
                .WherePasses(new ElementParameterFilter(
                    new FilterStringRule(
                        new ParameterValueProvider(new ElementId(BuiltInParameter.ALL_MODEL_TYPE_COMMENTS)),
                        new FilterStringEquals(), TypeCommentsBloco)))
                .OfType<FamilyInstance>()
                .Where(fi => fi.Location is LocationPoint p
                    && Math.Abs(p.Point.Z - cotaZ) <= toleranciaZ)
                .ToList();
        }

        private string Comparar(List<BlocoDxf> blocosDoCad, List<FamilyInstance> blocosDoProjeto, double cotaZ)
        {
            var deslocamento = UnitUtils.ConvertToInternalUnits(DeslocamentoDoGrauteCm, UnitTypeId.Centimeters);
            var tolerancia = UnitUtils.ConvertToInternalUnits(ToleranciaBuscaCm, UnitTypeId.Centimeters);

            var encontrados = 0;
            var naoEncontrados = 0;
            var exemplos = new List<string>();

            foreach (var blocoDoCad in blocosDoCad)
            {
                // Ponto do graute: origem do bloco mais o deslocamento no eixo X local.
                var pontoDoGraute = blocoDoCad.Posicao + blocoDoCad.EixoX.Normalize() * deslocamento;

                var maisProximo = blocosDoProjeto
                    .Select(fi => new
                    {
                        Instancia = fi,
                        Distancia = DistanciaNoPlano(((LocationPoint)fi.Location).Point, pontoDoGraute)
                    })
                    .Where(x => x.Distancia <= tolerancia)
                    .OrderBy(x => x.Distancia)
                    .FirstOrDefault();

                if (maisProximo == null)
                {
                    naoEncontrados++;

                    if (exemplos.Count < MaximoDeExemplos)
                        exemplos.Add($"NÃO ACHOU - graute em {EmCm(pontoDoGraute)}, rot {blocoDoCad.RotacaoGraus:F0}°");

                    continue;
                }

                encontrados++;

                if (exemplos.Count < MaximoDeExemplos)
                {
                    var distanciaCm = UnitUtils.ConvertFromInternalUnits(maisProximo.Distancia, UnitTypeId.Centimeters);

                    exemplos.Add(
                        $"OK - graute em {EmCm(pontoDoGraute)}, rot {blocoDoCad.RotacaoGraus:F0}° " +
                        $"-> bloco {maisProximo.Instancia.Id} a {distanciaCm:F1} cm");
                }
            }

            var cotaZcm = UnitUtils.ConvertFromInternalUnits(cotaZ, UnitTypeId.Centimeters);

            return
                $"Bloco procurado no CAD: {NomeDoBloco}\n" +
                $"Instâncias no CAD: {blocosDoCad.Count}\n" +
                $"Blocos do projeto na cota {cotaZcm:F1} cm: {blocosDoProjeto.Count}\n\n" +
                $"Com bloco correspondente (até {ToleranciaBuscaCm} cm): {encontrados}\n" +
                $"Sem correspondência: {naoEncontrados}\n\n" +
                string.Join("\n", exemplos);
        }

        private static double DistanciaNoPlano(XYZ a, XYZ b)
        {
            var dx = a.X - b.X;
            var dy = a.Y - b.Y;

            return Math.Sqrt(dx * dx + dy * dy);
        }

        private static string EmCm(XYZ ponto)
        {
            var x = UnitUtils.ConvertFromInternalUnits(ponto.X, UnitTypeId.Centimeters);
            var y = UnitUtils.ConvertFromInternalUnits(ponto.Y, UnitTypeId.Centimeters);

            return $"({x:F1}, {y:F1})";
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