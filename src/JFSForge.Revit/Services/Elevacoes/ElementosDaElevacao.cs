using Autodesk.Revit.DB;
using JFSForge.Revit.Domain;
using JFSForge.Revit.Services.ArmadorDeParedes;

namespace JFSForge.Revit.Services.Elevacoes
{
    /// <summary>
    /// Tudo o que a elevação de um conjunto de paredes precisa mostrar, achado com as detecções do plugin:
    /// a parede, os blocos (caixa → origem no sólido → orientação), o aço horizontal (ponto no eixo, correndo ao longo),
    /// portas e janelas hospedadas, e os demais modelos genéricos com o ponto dentro da parede (pilaretes, detalhes).
    /// </summary>
    internal static class ElementosDaElevacao
    {
        /// <summary>Folga em torno da espessura e da altura da parede para os modelos genéricos soltos.</summary>
        private static readonly double Folga = Unidades.Cm(2);

        public static List<ElementId> Das(Document doc, IEnumerable<Wall> paredes)
        {
            var lista = paredes.ToList();
            var ids = new HashSet<ElementId>();

            foreach (var parede in lista)
            {
                ids.Add(parede.Id);

                foreach (var acos in LimpadorDeParedes.AcosDaParede(doc, parede))
                    ids.Add(acos.Id);

                foreach (var insercao in parede.FindInserts(true, false, true, true))
                    ids.Add(insercao);

                foreach (var outro in ModelosGenericosNaParede(doc, parede))
                    ids.Add(outro);
            }

            foreach (var bloco in BlocosDaParede.Das(doc, lista))
                ids.Add(bloco);

            return ids.ToList();
        }

        /// <summary>Modelos genéricos que não são blocos (pilaretes, detalhes de barra...) com o ponto dentro da parede.</summary>
        private static IEnumerable<ElementId> ModelosGenericosNaParede(Document doc, Wall parede)
        {
            if (parede.Location is not LocationCurve local || parede.get_BoundingBox(null) is not { } caixa)
                return Enumerable.Empty<ElementId>();

            var eixo = local.Curve;
            var metadeDaEspessura = parede.Width / 2 + Folga;
            var contorno = new Outline(caixa.Min - new XYZ(Folga, Folga, Folga), caixa.Max + new XYZ(Folga, Folga, Folga));

            return new FilteredElementCollector(doc)
                .OfCategory(BuiltInCategory.OST_GenericModel)
                .WhereElementIsNotElementType()
                .WherePasses(new BoundingBoxIntersectsFilter(contorno))
                .Where(elemento => !RevitElementoIdentificador.IsBloco(elemento))
                .Where(elemento =>
                {
                    var ponto = PontoDeInsercao(elemento);
                    if (ponto == null || ponto.Z < caixa.Min.Z - Folga || ponto.Z > caixa.Max.Z + Folga)
                        return false;

                    // Project prende a projeção nas pontas do eixo: um ponto além da ponta só passa se estiver colado nela.
                    var projecao = eixo.Project(new XYZ(ponto.X, ponto.Y, eixo.GetEndPoint(0).Z));
                    return projecao != null && projecao.Distance <= metadeDaEspessura;
                })
                .Select(elemento => elemento.Id)
                .ToList();
        }

        private static XYZ? PontoDeInsercao(Element elemento) => elemento.Location switch
        {
            LocationPoint ponto => ponto.Point,
            LocationCurve curva => curva.Curve.Evaluate(0.5, true),
            _ => null,
        };
    }
}
