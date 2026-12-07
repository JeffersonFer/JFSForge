using Autodesk.Revit.DB;

namespace JFSForge.Revit.Services.ArmadorDeParedes
{
    /// <summary>O que a limpeza fez. Paredes impedidas não foram tocadas.</summary>
    internal sealed class ResultadoDaLimpeza
    {
        public int AcosApagados { get; set; }
        public int BlocosDesmarcados { get; set; }
        /// <summary>Blocos com canaleta dentro de grupo: ficaram como estavam.</summary>
        public int BlocosEmGrupo { get; set; }
        /// <summary>Paredes com aço horizontal dentro de grupo: nada foi apagado nelas.</summary>
        public List<ElementId> Impedidas { get; } = new();
        public List<string> Erros { get; } = new();
    }

    /// <summary>
    /// Limpa a armação horizontal de paredes: apaga todo o aço horizontal dentro delas (tipos de Framing Estrutural com
    /// Comentário de tipo "Graute Horizontal", feitos pelo Armador ou à mão) e põe SP_CANALETA = 0 em todos os blocos.
    /// É o primeiro passo de reprocessar: limpar e armar de novo deixa cada parede com um aço só, qualquer que seja o
    /// botão (Geral ou Seleção) que a armou antes.
    /// </summary>
    internal static class LimpadorDeParedes
    {
        /// <summary>Folga em torno da espessura e das pontas da parede ao procurar o aço dela.</summary>
        private static readonly double Folga = Unidades.Cm(1);

        /// <summary>Limpa as paredes (abre a própria transação). Parede com aço em grupo é pulada inteira.</summary>
        public static ResultadoDaLimpeza Limpar(Document doc, IReadOnlyCollection<Wall> paredes)
        {
            var resultado = new ResultadoDaLimpeza();
            if (paredes.Count == 0)
                return resultado;

            using var transacao = new Transaction(doc, "Armador de Paredes · limpar armações");
            transacao.Start();

            var apagar = new List<ElementId>();
            var liberadas = new List<Wall>();
            foreach (var parede in paredes)
            {
                var acos = AcosDaParede(doc, parede);
                if (acos.Any(EstaEmGrupo))
                {
                    resultado.Impedidas.Add(parede.Id);
                    resultado.Erros.Add($"Parede {parede.Id}: há aço horizontal dentro de grupo. Desagrupe para limpar e armar esta parede.");
                    continue;
                }

                apagar.AddRange(acos.Select(aco => aco.Id));
                liberadas.Add(parede);
            }

            foreach (var bloco in BlocosDaParede.Das(doc, liberadas).Select(doc.GetElement).OfType<Element>())
            {
                var canaleta = bloco.LookupParameter(ParametrosDoAco.Canaleta);
                if (canaleta == null || canaleta.IsReadOnly || canaleta.AsInteger() == 0)
                    continue;

                if (EstaEmGrupo(bloco))
                {
                    resultado.BlocosEmGrupo++;
                    continue;
                }

                canaleta.Set(0);
                resultado.BlocosDesmarcados++;
            }

            var distintos = apagar.Distinct().ToList();
            if (distintos.Count > 0)
                doc.Delete(distintos);
            resultado.AcosApagados = distintos.Count;

            transacao.Commit();
            return resultado;
        }

        /// <summary>
        /// Aço horizontal da parede: o ponto de inserção (no eixo, onde o Armador põe a barra) cai dentro da parede
        /// (espessura e comprimento, com folga, entre a base e o topo) e a barra corre ao longo dela.
        /// </summary>
        public static List<FamilyInstance> AcosDaParede(Document doc, Wall parede)
        {
            if (parede.Location is not LocationCurve local || parede.get_BoundingBox(null) is not { } caixa)
                return new List<FamilyInstance>();

            var eixo = local.Curve;
            var metadeDaEspessura = parede.Width / 2 + Folga;
            var direcao = eixo is Line linha ? linha.Direction : null;
            var contorno = new Outline(
                caixa.Min - new XYZ(Folga, Folga, Folga),
                caixa.Max + new XYZ(Folga, Folga, Folga));

            return new FilteredElementCollector(doc)
                .OfCategory(BuiltInCategory.OST_StructuralFraming)
                .WhereElementIsNotElementType()
                .WherePasses(new BoundingBoxIntersectsFilter(contorno))
                .OfType<FamilyInstance>()
                .Where(ParametrosDoAco.EhAcoHorizontal)
                .Where(aco =>
                {
                    if (aco.Location is not LocationPoint ponto)
                        return false;

                    var p = ponto.Point;
                    if (p.Z < caixa.Min.Z - Folga || p.Z > caixa.Max.Z + Folga)
                        return false;

                    var noPlano = new XYZ(p.X, p.Y, eixo.GetEndPoint(0).Z);
                    var projecao = eixo.Project(noPlano);
                    if (projecao == null || projecao.Distance > metadeDaEspessura)
                        return false;

                    // Barra de outra parede (perpendicular) que cai no encontro: corre na outra direção.
                    return direcao == null || Math.Abs(aco.HandOrientation.DotProduct(direcao)) > 0.9;
                })
                .ToList();
        }

        private static bool EstaEmGrupo(Element elemento) => elemento.GroupId != ElementId.InvalidElementId;
    }
}
