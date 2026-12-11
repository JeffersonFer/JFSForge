using Autodesk.Revit.DB;
using JFSForge.Core.Niveis;

namespace JFSForge.Revit.Services.Niveis
{
    /// <summary>
    /// Lê o topo de cada piso e viga do modelo, medido a partir da referência escolhida (ponto base, ponto de
    /// levantamento ou origem interna), e agrupa em níveis.
    /// <para>O topo é o parâmetro nativo "Elevação no topo" (STRUCTURAL_ELEVATION_AT_TOP) de pisos e vigas: já
    /// considera o deslocamento Z (usado para as tags de vigas invertidas). O topo da caixa envolvente só entra se o
    /// elemento não tiver o parâmetro.</para>
    /// </summary>
    internal static class LeitorDeNiveis
    {
        /// <summary>Os níveis do modelo inteiro.</summary>
        public static IReadOnlyList<NivelAgrupado> Ler(Document doc, ConfiguracaoDeNiveis config) =>
            AgrupadorDeNiveis.Agrupar(Topos(doc, config, vista: null), config.PrecisaoMm);

        /// <summary>Os níveis só dos pisos e vigas visíveis na vista.</summary>
        public static IReadOnlyList<NivelAgrupado> LerNaVista(Document doc, ConfiguracaoDeNiveis config, View vista) =>
            AgrupadorDeNiveis.Agrupar(Topos(doc, config, vista), config.PrecisaoMm);

        private static IEnumerable<TopoDeElemento> Topos(Document doc, ConfiguracaoDeNiveis config, View? vista)
        {
            var zDaReferencia = ZDaReferencia(doc, config.Referencia);
            var origemDoParametro = new Lazy<double>(() => OrigemDaElevacaoNoTopo.Z(doc));

            foreach (var (elemento, categoria) in Elementos(doc, config, vista))
            {
                var caixa = elemento.get_BoundingBox(null);
                if (caixa == null)
                    continue;

                var topo = caixa.Max.Z;
                if (OrigemDaElevacaoNoTopo.Valor(elemento) is double elevacao)
                    topo = elevacao + origemDoParametro.Value;

                var area = Unidades.EmMm(caixa.Max.X - caixa.Min.X) * Unidades.EmMm(caixa.Max.Y - caixa.Min.Y);
                yield return new TopoDeElemento(elemento.Id.Value, categoria, Unidades.EmMm(topo - zDaReferencia), area);
            }
        }

        /// <summary>
        /// Pisos (inclui lajes estruturais) e vigas: Quadro estrutural cujo tipo tem o Comentário de tipo configurado
        /// ("Viga de concreto" por padrão, a mesma regra do Unir Estrutura).
        /// </summary>
        private static IEnumerable<(Element Elemento, CategoriaDoNivel Categoria)> Elementos(Document doc, ConfiguracaoDeNiveis config, View? vista)
        {
            FilteredElementCollector Coletor() => vista == null ? new FilteredElementCollector(doc) : new FilteredElementCollector(doc, vista.Id);

            if (config.IncluirPisos)
                foreach (var piso in Coletor().OfCategory(BuiltInCategory.OST_Floors).WhereElementIsNotElementType().OfClass(typeof(Floor)))
                    yield return (piso, CategoriaDoNivel.Piso);

            if (config.IncluirVigas)
            {
                var comentario = config.ComentarioDasVigasEmUso;
                foreach (var viga in Coletor().OfCategory(BuiltInCategory.OST_StructuralFraming).WhereElementIsNotElementType()
                             .OfClass(typeof(FamilyInstance)).Cast<FamilyInstance>()
                             .Where(instancia => EhViga(instancia, comentario)))
                    yield return (viga, CategoriaDoNivel.Viga);
            }
        }

        private static bool EhViga(FamilyInstance instancia, string comentario) =>
            string.Equals(instancia.Symbol?.get_Parameter(BuiltInParameter.ALL_MODEL_TYPE_COMMENTS)?.AsString()?.Trim(), comentario,
                StringComparison.OrdinalIgnoreCase);

        /// <summary>Z (interno) do ponto de onde as cotas são medidas.</summary>
        private static double ZDaReferencia(Document doc, ReferenciaDeCota referencia) => referencia switch
        {
            ReferenciaDeCota.PontoBase => BasePoint.GetProjectBasePoint(doc).Position.Z,
            ReferenciaDeCota.PontoDeLevantamento => BasePoint.GetSurveyPoint(doc).Position.Z,
            _ => 0,
        };
    }
}
