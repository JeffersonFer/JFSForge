using Autodesk.Revit.DB;

namespace JFSForge.Revit.Services
{
    /// <summary>Conversão entre cm/mm e a unidade interna do Revit (pés). Comum a todas as ferramentas.</summary>
    internal static class Unidades
    {
        public static double Cm(double cm) => UnitUtils.ConvertToInternalUnits(cm, UnitTypeId.Centimeters);
        public static double EmCm(double pes) => UnitUtils.ConvertFromInternalUnits(pes, UnitTypeId.Centimeters);

        public static double Mm(double mm) => UnitUtils.ConvertToInternalUnits(mm, UnitTypeId.Millimeters);
        public static double EmMm(double pes) => UnitUtils.ConvertFromInternalUnits(pes, UnitTypeId.Millimeters);
    }
}
