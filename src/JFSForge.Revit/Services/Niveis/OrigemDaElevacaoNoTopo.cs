using Autodesk.Revit.DB;

namespace JFSForge.Revit.Services.Niveis
{
    /// <summary>
    /// O parâmetro "Elevação no topo" (STRUCTURAL_ELEVATION_AT_TOP) e de qual origem ele é medido no projeto.
    /// <para>A documentação da API não diz a origem (interna, ponto base ou ponto de levantamento), então ela é
    /// descoberta no próprio projeto: em pisos e em vigas sem deslocamento Z, o parâmetro e o topo da geometria são a
    /// mesma altura; a diferença entre os dois mostra a origem. Fica a candidata mais perto da diferença mediana.</para>
    /// </summary>
    internal static class OrigemDaElevacaoNoTopo
    {
        /// <summary>Quantos elementos bastam para decidir.</summary>
        private const int Amostras = 200;

        /// <summary>O valor do parâmetro (pés), ou null se o elemento não o tem.</summary>
        public static double? Valor(Element elemento) =>
            elemento.get_Parameter(BuiltInParameter.STRUCTURAL_ELEVATION_AT_TOP) is { HasValue: true, StorageType: StorageType.Double } parametro
                ? parametro.AsDouble()
                : null;

        /// <summary>Z interno da origem do parâmetro: Z interno do topo = valor do parâmetro + isto.</summary>
        public static double Z(Document doc)
        {
            var candidatas = new[]
            {
                BasePoint.GetProjectBasePoint(doc).Position.Z,
                0.0, // origem interna
                BasePoint.GetSurveyPoint(doc).Position.Z,
            };

            var diferencas = Comparaveis(doc)
                .Select(elemento => (Caixa: elemento.get_BoundingBox(null), Valor: Valor(elemento)))
                .Where(par => par.Caixa != null && par.Valor != null)
                .Select(par => par.Caixa!.Max.Z - par.Valor!.Value)
                .Take(Amostras)
                .OrderBy(diferenca => diferenca)
                .ToList();

            // Sem amostras: o ponto base, a origem que o Revit usa por padrão nas cotas de elevação.
            if (diferencas.Count == 0)
                return candidatas[0];

            var mediana = diferencas[diferencas.Count / 2];
            return candidatas.OrderBy(candidata => Math.Abs(candidata - mediana)).First();
        }

        /// <summary>Pisos e vigas cujo topo da geometria é o do parâmetro (vigas sem deslocamento Z).</summary>
        private static IEnumerable<Element> Comparaveis(Document doc)
        {
            foreach (var piso in new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_Floors).WhereElementIsNotElementType().OfClass(typeof(Floor)))
                yield return piso;

            foreach (var viga in new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_StructuralFraming).WhereElementIsNotElementType()
                         .OfClass(typeof(FamilyInstance)))
            {
                var deslocamento = viga.get_Parameter(BuiltInParameter.Z_OFFSET_VALUE);
                if (deslocamento != null && Math.Abs(deslocamento.AsDouble()) < 1e-6)
                    yield return viga;
            }
        }
    }
}
