using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using JFSForge.Revit.Application;
using JFSForge.Revit.Entities;
using JFSForge.Revit.Services;

namespace JFSForge.Revit.Commands
{
    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    public class GrautearPeloCadCommand : IExternalCommand
    {
        // ===== Regras por bloco do CAD =====
        // Para cada nome, os deslocamentos em cm no eixo X local do bloco.
        // Um valor por graute. Blocos sem regra aqui são ignorados.
        private static readonly Dictionary<string, double[]> RegrasPorBloco = new()
        {
            ["P2015G"] = new[] { 0.0 },
            ["P3515G1"] = new[] { 7.5 },
            ["P3515G2"] = new[] { -10.0 },
            ["P3515F"] = new[] { -10.0, 7.5 },
            ["P4015G"] = new[] { 10.0 },
            ["P4015F"] = new[] { 10.0, -10.0 },
            ["P5515G1"] = new[] { 0.0 },
            ["P5515G2"] = new[] { 0.0, 17.5 },
            ["P5515F"] = new[] { 0.0, 17.5, -17.5 },
        };

        // ===== Tolerâncias =====
        private const double RaioDeCandidatosCm = 40.0;      // blocos que podem ter um septo perto
        private const double ToleranciaZCm = 2.0;            // cota dos blocos do projeto
        private const double ToleranciaGrauteExistenteCm = 1.0;

        private const string TypeCommentsBloco = "Bloco";
        private const int MaximoDeAvisosExibidos = 20;

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            if (!ControleExpiracao.EstaValido())
            {
                TaskDialog.Show("JFS Forge - Versão Expirada", ControleExpiracao.ObterMensagemExpiracao());
                return Result.Failed;
            }

            try
            {
                var uidoc = commandData.Application.ActiveUIDocument;
                var doc = uidoc.Document;

                TaskDialog.Show("Grautear pelo CAD",
                    "Selecione o CAD importado com os blocos do Alvest.");

                var referenciaDoCad = uidoc.Selection.PickObject(
                    ObjectType.Element, new FiltroDeImport(), "Selecione o CAD importado");

                if (doc.GetElement(referenciaDoCad) is not ImportInstance import)
                    return Result.Cancelled;

                TaskDialog.Show("Grautear pelo CAD",
                    "Selecione um bloco da fiada que será grauteada; ele define a cota de trabalho.");

                var referenciaDoBase = uidoc.Selection.PickObject(
                    ObjectType.Element, new FiltroDeBloco(doc), "Selecione um bloco base (define a cota Z)");

                if (doc.GetElement(referenciaDoBase) is not FamilyInstance blocoBase
                    || blocoBase.Location is not LocationPoint pontoBase)
                {
                    TaskDialog.Show("Grautear pelo CAD", "O bloco base não tem ponto de localização.");
                    return Result.Cancelled;
                }

                var cotaZ = pontoBase.Point.Z;

                var detailSymbol = ObterSymbol(doc, BuiltInCategory.OST_DetailComponents, "SEPTO");

                if (detailSymbol == null)
                {
                    TaskDialog.Show("Error!", "Família de SEPTO não carregada!");
                    return Result.Failed;
                }

                if (!detailSymbol.IsActive)
                    detailSymbol.Activate();

                var pilarete2BarrasSymbol = ObterSymbol(doc, BuiltInCategory.OST_GenericModel, "GRAUTE VERTICAL 2 BARRAS");

                if (pilarete2BarrasSymbol == null)
                {
                    TaskDialog.Show("Error!", "Família de GRAUTE VERTICAL 2 BARRAS não carregada!");
                    return Result.Failed;
                }

                if (!pilarete2BarrasSymbol.IsActive)
                    pilarete2BarrasSymbol.Activate();

                var pontos = ObterPontosDeGraute(doc, import, cotaZ);
                var blocosDoProjeto = ColetarBlocosDoProjeto(doc, cotaZ);
                var grautesExistentes = ColetarGrautesExistentes(doc, cotaZ);

                var criados = 0;
                var jaExistiam = 0;
                var avisos = new List<string>();

                var raio = UnitUtils.ConvertToInternalUnits(RaioDeCandidatosCm, UnitTypeId.Centimeters);
                var toleranciaGraute = UnitUtils.ConvertToInternalUnits(ToleranciaGrauteExistenteCm, UnitTypeId.Centimeters);

                using (var tg = new TransactionGroup(doc, "Grautear pelo CAD"))
                {
                    try
                    {
                        tg.Start();

                        // Cria de uma vez os septos de todos os blocos que podem servir.
                        var blocosUsados = new HashSet<ElementId>();

                        foreach (var ponto in pontos)
                        {
                            foreach (var candidato in blocosDoProjeto.Where(fi =>
                                DistanciaNoPlano(((LocationPoint)fi.Location).Point, ponto.Posicao) <= raio))
                            {
                                if (blocosUsados.Add(candidato.Id))
                                    new BlocoRevit(candidato).CriarSeptosTemporarios(doc, detailSymbol);
                            }
                        }

                        var septos = ColetarSeptos(doc)
                            .Select(fi => new { Instancia = fi, Origem = fi.GetTransform().Origin })
                            .ToList();

                        // Guarda os grautes criados nesta execução, para dois pontos
                        // do CAD não caírem no mesmo septo.
                        var posicoesGrauteadas = new List<XYZ>(grautesExistentes);

                        foreach (var ponto in pontos)
                        {
                            var maisProximo = septos
                                .Select(s => new { s.Instancia, s.Origem, Distancia = DistanciaNoPlano(s.Origem, ponto.Posicao) })
                                .OrderBy(s => s.Distancia)
                                .FirstOrDefault();

                            if (maisProximo == null)
                            {
                                avisos.Add($"{ponto.NomeDoBloco} em {EmCm(ponto.Posicao)}: nenhum septo disponível");
                                continue;
                            }

                            if (posicoesGrauteadas.Any(p => DistanciaNoPlano(p, maisProximo.Origem) <= toleranciaGraute))
                            {
                                jaExistiam++;
                                continue;
                            }

                            var septo = new SeptoRevit(maisProximo.Instancia);

                            XYZ septoBasisX = septo.SeptoTransform.BasisX;
                            double angle = Math.Atan2(septoBasisX.Y, septoBasisX.X);

                            using (Transaction tx = new Transaction(doc, "Criar Pilarete"))
                            {
                                tx.Start();

                                tx.SetFailureHandlingOptions(
                                    tx.GetFailureHandlingOptions()
                                     .SetDelayedMiniWarnings(true));

                                XYZ pointInstance = new XYZ(septo.SeptoOrigin.X, septo.SeptoOrigin.Y, cotaZ);
                                FamilyInstance pilareteInstance = doc.Create.NewFamilyInstance(
                                    pointInstance, pilarete2BarrasSymbol, StructuralType.NonStructural);

                                pilareteInstance.LookupParameter("SEPTO")?.Set(septo.Tipo);

                                if (Math.Abs(angle) > 1e-9)
                                {
                                    Line axix = Line.CreateBound(septo.SeptoOrigin, septo.SeptoOrigin + XYZ.BasisZ);
                                    ElementTransformUtils.RotateElement(doc, pilareteInstance.Id, axix, angle);
                                }

                                tx.Commit();
                            }

                            posicoesGrauteadas.Add(maisProximo.Origem);
                            criados++;
                        }

                        var septosCollector = ColetarSeptos(doc);

                        using (Transaction deleteTx = new Transaction(doc, "Deletar Septos Temporários"))
                        {
                            deleteTx.Start();
                            doc.Delete(septosCollector.Select(s => s.Id).ToList());
                            deleteTx.Commit();
                        }

                        tg.Assimilate();
                    }
                    catch (Exception e)
                    {
                        tg.RollBack();
                        TaskDialog.Show("Error", $"Erro ao grautear pelo CAD: {e.Message}");
                        return Result.Failed;
                    }
                }

                MostrarResumo(pontos, criados, jaExistiam, avisos);
                return Result.Succeeded;
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                return Result.Cancelled;
            }
            catch (Exception ex)
            {
                TaskDialog.Show("Error", ex.Message);
                return Result.Failed;
            }
        }

        private class PontoDeGraute
        {
            public string NomeDoBloco { get; set; } = string.Empty;
            public XYZ Posicao { get; set; } = XYZ.Zero;
        }

        /// <summary>
        /// Pontos de graute do CAD, um por deslocamento da regra de cada bloco,
        /// já sem as duplicatas que a leitura devolve.
        /// </summary>
        private List<PontoDeGraute> ObterPontosDeGraute(Document doc, ImportInstance import, double cotaZ)
        {
            var pontos = new List<PontoDeGraute>();

            var blocosDoCad = LeitorDeBlocosDxf.Executar(doc, import).Blocos
                .GroupBy(b => $"{b.Nome}|{b.Posicao.X:F4}|{b.Posicao.Y:F4}|{b.RotacaoGraus:F1}")
                .Select(g => g.First())
                .ToList();

            foreach (var bloco in blocosDoCad)
            {
                var regra = RegrasPorBloco.FirstOrDefault(r =>
                    r.Key.Equals(bloco.Nome, StringComparison.OrdinalIgnoreCase));

                if (regra.Value == null)
                    continue;   // bloco sem regra cadastrada: ignorado

                foreach (var deslocamentoCm in regra.Value)
                {
                    var deslocamento = UnitUtils.ConvertToInternalUnits(deslocamentoCm, UnitTypeId.Centimeters);
                    var ponto = bloco.Posicao + bloco.EixoX.Normalize() * deslocamento;

                    pontos.Add(new PontoDeGraute
                    {
                        NomeDoBloco = bloco.Nome,
                        Posicao = new XYZ(ponto.X, ponto.Y, cotaZ)
                    });
                }
            }

            return pontos;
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
                .Where(fi => fi.Location is LocationPoint p && Math.Abs(p.Point.Z - cotaZ) <= toleranciaZ)
                .ToList();
        }

        /// <summary>
        /// Posições dos grautes verticais que já existem na cota, para não duplicar.
        /// </summary>
        private List<XYZ> ColetarGrautesExistentes(Document doc, double cotaZ)
        {
            var toleranciaZ = UnitUtils.ConvertToInternalUnits(ToleranciaZCm, UnitTypeId.Centimeters);

            return new FilteredElementCollector(doc)
                .OfCategory(BuiltInCategory.OST_GenericModel)
                .WhereElementIsNotElementType()
                .OfType<FamilyInstance>()
                .Where(fi => fi.Symbol.FamilyName == "GRAUTE VERTICAL 2 BARRAS")
                .Where(fi => fi.Location is LocationPoint p && Math.Abs(p.Point.Z - cotaZ) <= toleranciaZ)
                .Select(fi => ((LocationPoint)fi.Location).Point)
                .ToList();
        }

        private List<FamilyInstance> ColetarSeptos(Document doc)
        {
            return new FilteredElementCollector(doc)
                .OfCategory(BuiltInCategory.OST_DetailComponents)
                .WhereElementIsNotElementType()
                .OfType<FamilyInstance>()
                .Where(fi => fi.Name == "SEPTO")
                .ToList();
        }

        private FamilySymbol? ObterSymbol(Document doc, BuiltInCategory categoria, string nomeDaFamilia)
        {
            return new FilteredElementCollector(doc)
                .OfClass(typeof(FamilySymbol))
                .OfCategory(categoria)
                .WherePasses(new ElementParameterFilter(
                    new FilterStringRule(
                        new ParameterValueProvider(new ElementId(BuiltInParameter.SYMBOL_FAMILY_NAME_PARAM)),
                        new FilterStringEquals(), nomeDaFamilia)))
                .FirstOrDefault() as FamilySymbol;
        }

        private void MostrarResumo(List<PontoDeGraute> pontos, int criados, int jaExistiam, List<string> avisos)
        {
            var porBloco = pontos
                .GroupBy(p => p.NomeDoBloco)
                .OrderBy(g => g.Key)
                .Select(g => $"   {g.Key}: {g.Count()} ponto(s)");

            var texto =
                $"Pontos de graute: {pontos.Count}\n" +
                string.Join("\n", porBloco) + "\n\n" +
                $"Grautes criados: {criados}\n" +
                $"Já existiam: {jaExistiam}\n" +
                $"Avisos: {avisos.Count}";

            if (avisos.Count > 0)
            {
                texto += "\n\nGrautes não colocados (coordenadas em cm):\n" +
                    string.Join("\n", avisos.Take(MaximoDeAvisosExibidos));

                if (avisos.Count > MaximoDeAvisosExibidos)
                    texto += $"\n... e mais {avisos.Count - MaximoDeAvisosExibidos}";
            }

            TaskDialog.Show("Grautear pelo CAD", texto);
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