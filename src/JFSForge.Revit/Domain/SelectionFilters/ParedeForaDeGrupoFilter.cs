using Autodesk.Revit.DB;
using Autodesk.Revit.UI.Selection;

namespace JFSForge.Revit.Domain.SelectionFilters
{
    /// <summary>Parede estrutural que ainda não está num grupo do Revit (Agrupar Elementos não agrupa de novo).</summary>
    internal class ParedeForaDeGrupoFilter : ISelectionFilter
    {
        public bool AllowElement(Element elem) =>
            RevitElementoIdentificador.IsParedeEstrutural(elem) && elem.GroupId == ElementId.InvalidElementId;

        public bool AllowReference(Reference reference, XYZ position) => false;
    }
}
