using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace JFSForge.Revit.Commands
{
    // Parede, aberturas, blocos e septos lidos do modelo, usados por vários comandos e pelo Armador de Paredes
    // (namespace mantido em Commands para não mudar as referências).

    public class Parede
    {
        private readonly ElementId _id;
        private readonly Wall _wallElement;
        private readonly Document _doc;
        private readonly BuiltInCategory _category;

        private readonly Lazy<IEnumerable<Solid>> _solids;
        private readonly Lazy<List<FamilyInstance>> _familyInstances;
        private readonly Lazy<List<Bloco>> _blocos;

        public ElementId Id => _id;
        public List<FamilyInstance> Portas { get; private set; }
        public List<FamilyInstance> Janelas { get; private set; }
        public Wall WallElement => _wallElement;
        public BoundingBoxXYZ WallBoundingBox { get; private set; }
        public Outline WallOutline { get; private set; }
        public XYZ VetorDirecaoParede { get; private set; }

        public IEnumerable<Solid> WallGeometrySolid => _solids.Value;
        public List<FamilyInstance> WallBlocosFamilyInstances => _familyInstances.Value;
        public List<Bloco> WallBlocos => _blocos.Value;

        public Parede(Wall wallElement, Document doc,
            BuiltInCategory category = BuiltInCategory.OST_GenericModel)
        {
            _id = wallElement.Id;
            _wallElement = wallElement;
            _doc = doc;
            _category = category;

            InitializeBoundingBox();
            InitializeDirecao();

            _solids = new Lazy<IEnumerable<Solid>>(
                () => _wallElement.get_Geometry(new Options()).Cast<Solid>()
            );
            _familyInstances = new Lazy<List<FamilyInstance>>(LoadFamilyInstances);
            _blocos = new Lazy<List<Bloco>>(
                () => WallBlocosFamilyInstances.Select(b => new Bloco(b)).ToList()
            );

            Portas = InitializePortasOuJanelas(BuiltInCategory.OST_Doors);
            Janelas = InitializePortasOuJanelas(BuiltInCategory.OST_Windows);
        }

        private void InitializeBoundingBox()
        {
            WallBoundingBox = _wallElement.get_BoundingBox(null);
            WallOutline = new Outline(WallBoundingBox.Min, WallBoundingBox.Max);
        }

        private void InitializeDirecao()
        {
            var curve = ((LocationCurve)_wallElement.Location).Curve;
            var inicio = curve.GetEndPoint(0);
            var fim = curve.GetEndPoint(1);
            VetorDirecaoParede = fim.Subtract(inicio).Normalize();
        }

        private List<FamilyInstance> LoadFamilyInstances()
        {
            Solid wallSolid = ObterSolido(_wallElement);

            if (wallSolid == null)
            {
                TaskDialog.Show("Diagnóstico", "wallSolid é null — ObterSolido não encontrou sólido na parede.");
                return new List<FamilyInstance>();
            }

            return new FilteredElementCollector(_doc)
                .OfCategory(_category)
                .WhereElementIsNotElementType()
                .WherePasses(new BoundingBoxIntersectsFilter(WallOutline))
                .WherePasses(new ElementParameterFilter(
                    new FilterStringRule(
                        new ParameterValueProvider(new ElementId(BuiltInParameter.ALL_MODEL_TYPE_COMMENTS)),
                        new FilterStringEquals(), "Bloco")))
                .Cast<FamilyInstance>()
                .Where(fi =>
                {
                    XYZ blocoHandVector = fi.HandOrientation.Normalize();
                    XYZ crossProduct = blocoHandVector.CrossProduct(VetorDirecaoParede);
                    return crossProduct.IsAlmostEqualTo(XYZ.Zero);
                })
                .Where(fi =>
                {
                    if (fi.Location is not LocationPoint locationPoint)
                    {
                        return false;
                    }

                    else
                    {
                        try
                        {
                            return PontoEstaDentroDoSolido(locationPoint.Point, wallSolid);
                        }
                        catch (Exception e)
                        {
                            TaskDialog.Show("Error", e.Message);
                            return false;
                        }
                    }

                })
                .ToList();
        }

        private Solid ObterSolido(Element elemento)
        {
            Options geomOptions = new Options
            {
                ComputeReferences = false,
                DetailLevel = ViewDetailLevel.Fine,
                IncludeNonVisibleObjects = true
            };

            GeometryElement geomElement = elemento.get_Geometry(geomOptions);

            if (geomElement == null) return null;

            foreach (GeometryObject geomObj in geomElement)
            {
                if (geomObj is Solid solid && solid.Volume > 0)
                    return solid;

                if (geomObj is GeometryInstance geomInstance)
                {
                    foreach (GeometryObject instanceObj in geomInstance.GetInstanceGeometry())
                    {
                        if (instanceObj is Solid instanceSolid && instanceSolid.Volume > 0)
                            return instanceSolid;
                    }
                }
            }

            return null;
        }

        private bool PontoEstaDentroDoSolido(XYZ ponto, Solid solid)
        {
            try
            {
                double tamanho = 0.05;

                CurveLoop perfil = new CurveLoop();
                perfil.Append(Line.CreateBound(
                    new XYZ(ponto.X - tamanho, ponto.Y - tamanho, ponto.Z),
                    new XYZ(ponto.X + tamanho, ponto.Y - tamanho, ponto.Z)));
                perfil.Append(Line.CreateBound(
                    new XYZ(ponto.X + tamanho, ponto.Y - tamanho, ponto.Z),
                    new XYZ(ponto.X + tamanho, ponto.Y + tamanho, ponto.Z)));
                perfil.Append(Line.CreateBound(
                    new XYZ(ponto.X + tamanho, ponto.Y + tamanho, ponto.Z),
                    new XYZ(ponto.X - tamanho, ponto.Y + tamanho, ponto.Z)));
                perfil.Append(Line.CreateBound(
                    new XYZ(ponto.X - tamanho, ponto.Y + tamanho, ponto.Z),
                    new XYZ(ponto.X - tamanho, ponto.Y - tamanho, ponto.Z)));

                Solid cubo = GeometryCreationUtilities.CreateExtrusionGeometry(
                    new List<CurveLoop> { perfil },
                    XYZ.BasisZ,
                    tamanho * 2);

                Solid intersecao = BooleanOperationsUtils.ExecuteBooleanOperation(
                    solid,
                    cubo,
                    BooleanOperationsType.Intersect);

                return intersecao != null && intersecao.Volume > 0;
            }
            catch
            {
                return false;
            }
        }

        private List<FamilyInstance> InitializePortasOuJanelas(BuiltInCategory category)
        {
            return new FilteredElementCollector(_doc)
                .OfCategory(category)
                .WhereElementIsNotElementType()
                .Cast<FamilyInstance>()
                .Where(fi => fi.Host != null && fi.Host.Id == _id)
                .ToList();
        }
    }

    public class Porta
    {
        public FamilyInstance PortaFamilyInstance { get; set; }
        public double Altura { get; set; }
        public double Espessura { get; set; }
        public double Comprimento { get; set; }
        public double Peitoril { get; set; }
        public Transform PortaTransform { get; set; }
        public Solid SolidPorta { get; set; }

        public Porta(FamilyInstance portaFamilyInstance)
        {
            PortaFamilyInstance = portaFamilyInstance;
        }

        public void AtualizarDimensoes(double espessura)
        {
            if (PortaFamilyInstance != null)
            {
                Altura = PortaFamilyInstance.Symbol.get_Parameter(BuiltInParameter.DOOR_HEIGHT).AsDouble();
                Comprimento = PortaFamilyInstance.Symbol.get_Parameter(BuiltInParameter.DOOR_WIDTH).AsDouble();
                Espessura = UnitUtils.ConvertToInternalUnits(espessura, UnitTypeId.Centimeters);
                Peitoril = PortaFamilyInstance.get_Parameter(BuiltInParameter.INSTANCE_SILL_HEIGHT_PARAM).AsDouble();
                PortaTransform = PortaFamilyInstance.GetTransform();
            }
        }

        public void AtualizarSolid()
        {
            SolidPorta = SolidExtractor.ExtrairSolido(PortaFamilyInstance, PortaTransform, Altura, Comprimento, Espessura);
        }
    }

    public class Janela
    {
        public FamilyInstance JanelaFamilyInstance { get; set; }
        public double Altura { get; set; }
        public double Espessura { get; set; }
        public double Comprimento { get; set; }
        public double Peitoril { get; set; }
        public Transform JanelaTransform { get; set; }

        public Solid JanelaSolid { get; set; }

        public Janela(FamilyInstance janelaFamilyInstance)
        {
            JanelaFamilyInstance = janelaFamilyInstance;
        }

        public void AtualizarDimensoes(double espessura)
        {
            if (JanelaFamilyInstance != null)
            {
                Altura = JanelaFamilyInstance.Symbol.get_Parameter(BuiltInParameter.WINDOW_HEIGHT).AsDouble();
                Comprimento = JanelaFamilyInstance.Symbol.get_Parameter(BuiltInParameter.WINDOW_WIDTH).AsDouble();
                Espessura = UnitUtils.ConvertToInternalUnits(espessura, UnitTypeId.Centimeters);
                Peitoril = JanelaFamilyInstance.get_Parameter(BuiltInParameter.INSTANCE_SILL_HEIGHT_PARAM).AsDouble();
                JanelaTransform = JanelaFamilyInstance.GetTransform();
            }
        }

        public void AtualizarSolid()
        {
            JanelaSolid = SolidExtractor.ExtrairSolido(JanelaFamilyInstance, JanelaTransform, Altura, Comprimento, Espessura);
        }
    }

    public class Bloco
    {
        public Autodesk.Revit.DB.FamilyInstance BlocoFamilyInstance { get; set; }
        public Autodesk.Revit.DB.Transform BlocoTransform { get; set; }
        public double BlocoLargura { get; set; }
        public double BlocoComprimento { get; set; }
        public double BlocoAltura { get; set; }
        public Septo? Septo1 { get; set; }
        public Septo? Septo2 { get; set; }
        public Septo? Septo3 { get; set; }
        public Bloco(Autodesk.Revit.DB.FamilyInstance blocoFamilyInstance)
        {
            BlocoFamilyInstance = blocoFamilyInstance;
            BlocoTransform = blocoFamilyInstance.GetTransform();
            BlocoLargura = UnitUtils.ConvertFromInternalUnits(blocoFamilyInstance.Symbol.LookupParameter("Largura").AsDouble(), UnitTypeId.Centimeters);
            BlocoComprimento = UnitUtils.ConvertFromInternalUnits(blocoFamilyInstance.Symbol.LookupParameter("Comprimento").AsDouble(), UnitTypeId.Centimeters);
            BlocoAltura = UnitUtils.ConvertFromInternalUnits(blocoFamilyInstance.LookupParameter("SP_H_BLOCO").AsDouble(), UnitTypeId.Centimeters);
        }

        public Solid CriarSolidoBloco()
        {
            XYZ origin = BlocoTransform.Origin;
            XYZ basisX = BlocoTransform.BasisX;
            XYZ basisY = BlocoTransform.BasisY;
            XYZ basisZ = BlocoTransform.BasisZ;

            var largSobre2 = UnitUtils.ConvertToInternalUnits(BlocoLargura / 2, UnitTypeId.Centimeters);
            var compSobre2 = UnitUtils.ConvertToInternalUnits(BlocoComprimento / 2, UnitTypeId.Centimeters);

            XYZ ponto1 = new XYZ(-compSobre2, -largSobre2, 0);
            XYZ ponto2 = new XYZ(compSobre2, -largSobre2, 0);
            XYZ ponto3 = new XYZ(compSobre2, largSobre2, 0);
            XYZ ponto4 = new XYZ(-compSobre2, largSobre2, 0);

            CurveLoop perfil = new CurveLoop();
            perfil.Append(Line.CreateBound(ponto1, ponto2));
            perfil.Append(Line.CreateBound(ponto2, ponto3));
            perfil.Append(Line.CreateBound(ponto3, ponto4));
            perfil.Append(Line.CreateBound(ponto4, ponto1));

            Solid solidOrigem = GeometryCreationUtilities.CreateExtrusionGeometry(
                new List<CurveLoop> { perfil },
                XYZ.BasisZ, UnitUtils.ConvertToInternalUnits(BlocoAltura, UnitTypeId.Centimeters));

            Solid solidPosicionado;
            try
            {
                LocationPoint locationPoint = BlocoFamilyInstance.Location as LocationPoint;
                XYZ posicao = locationPoint.Point;
                double rotacao = locationPoint.Rotation;

                Transform tRotacao = Transform.CreateRotation(XYZ.BasisZ, rotacao);
                Transform tTranslacao = Transform.CreateTranslation(new XYZ(posicao.X, posicao.Y, posicao.Z + UnitUtils.ConvertToInternalUnits(1, UnitTypeId.Centimeters)));
                Transform transform = tTranslacao.Multiply(tRotacao);

                solidPosicionado = SolidUtils.CreateTransformed(solidOrigem, transform);
            }
            finally
            {
                solidOrigem.Dispose();
            }

            return solidPosicionado;
        }

    }

    public static class SolidExtractor
    {
        public static Solid ExtrairSolido(FamilyInstance familyInstance, Transform elementTransform, double altura, double comprimento, double largura)
        {
            XYZ origin = elementTransform.Origin;
            XYZ basisX = elementTransform.BasisX;
            XYZ basisY = elementTransform.BasisY;
            XYZ basisZ = elementTransform.BasisZ;

            var largSobre2 = largura / 2;
            var compSobre2 = comprimento / 2;

            XYZ ponto1 = new XYZ(-compSobre2, -largSobre2, 0);
            XYZ ponto2 = new XYZ(compSobre2, -largSobre2, 0);
            XYZ ponto3 = new XYZ(compSobre2, largSobre2, 0);
            XYZ ponto4 = new XYZ(-compSobre2, largSobre2, 0);

            CurveLoop perfil = new CurveLoop();
            perfil.Append(Line.CreateBound(ponto1, ponto2));
            perfil.Append(Line.CreateBound(ponto2, ponto3));
            perfil.Append(Line.CreateBound(ponto3, ponto4));
            perfil.Append(Line.CreateBound(ponto4, ponto1));

            Solid solidOrigem = GeometryCreationUtilities.CreateExtrusionGeometry(
                new List<CurveLoop> { perfil },
                XYZ.BasisZ, altura);

            try
            {
                LocationPoint locationPoint = familyInstance.Location as LocationPoint;
                XYZ posicao = locationPoint.Point;
                double rotacao = locationPoint.Rotation;

                Transform tRotacao = Transform.CreateRotation(XYZ.BasisZ, rotacao);
                Transform tTranslacao = Transform.CreateTranslation(new XYZ(posicao.X, posicao.Y, posicao.Z));
                Transform transform = tTranslacao.Multiply(tRotacao);

                return SolidUtils.CreateTransformed(solidOrigem, transform);
            }
            finally
            {
                solidOrigem.Dispose();
            }
        }
    }

    public class Septo
    {
        public Autodesk.Revit.DB.FamilyInstance SeptoFamilyInstance { get; set; }
        public int Tipo { get; set; }

        public Transform SeptoTransform { get; set; }
        public XYZ SeptoOrigin { get; set; }

        public Septo(FamilyInstance familyInstance)
        {
            SeptoFamilyInstance = familyInstance;
            Tipo = familyInstance.LookupParameter("TIPO")?.AsInteger() ?? 1;
            SeptoTransform = familyInstance.GetTransform();
            SeptoOrigin = SeptoTransform.Origin;
        }
    }
}
