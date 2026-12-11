using Autodesk.Revit.DB;
using JFSForge.Core.Niveis;

namespace JFSForge.Revit.Services.Niveis
{
    /// <summary>Cores e preenchimentos em comum entre os filtros e a legenda dos níveis.</summary>
    internal static class GraficosDeNiveis
    {
        /// <summary>"#RRGGBB" → cor do Revit.</summary>
        public static Color Cor(string hex)
        {
            var (r, g, b) = PaletaDeNiveis.Componentes(hex);
            return new Color(r, g, b);
        }

        /// <summary>O padrão de preenchimento sólido (desenho) do projeto; InvalidElementId se não houver.</summary>
        public static ElementId PreenchimentoSolido(Document doc) =>
            new FilteredElementCollector(doc)
                .OfClass(typeof(FillPatternElement))
                .Cast<FillPatternElement>()
                .FirstOrDefault(padrao => padrao.GetFillPattern() is { IsSolidFill: true, Target: FillPatternTarget.Drafting })
                ?.Id
            ?? ElementId.InvalidElementId;

        /// <summary>Superfície e corte pintados de sólido na cor do nível.</summary>
        public static OverrideGraphicSettings Pintura(Color cor, ElementId solido)
        {
            var pintura = new OverrideGraphicSettings()
                .SetSurfaceForegroundPatternColor(cor)
                .SetCutForegroundPatternColor(cor);
            if (solido != ElementId.InvalidElementId)
                pintura.SetSurfaceForegroundPatternId(solido).SetCutForegroundPatternId(solido);
            return pintura;
        }
    }
}
