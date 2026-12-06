using Autodesk.Revit.DB;
using Autodesk.Revit.UI.Selection;

namespace JFSForge.Revit.Commands
{
    // Filtros de seleção usados por vários comandos (namespace mantido em Commands para não mudar as referências).

    /// <summary>Filtro de seleção por funções: o elemento e, opcionalmente, a referência.</summary>
    public class ElementSelectionFilter : ISelectionFilter
    {
        private readonly Func<Element, bool> _validateElement;
        private readonly Func<Reference, bool>? _validateReference;

        public ElementSelectionFilter(Func<Element, bool> validateElement)
        {
            _validateElement = validateElement;
        }

        public ElementSelectionFilter(Func<Element, bool> validateElement, Func<Reference, bool> validateReference) : this(validateElement)
        {
            _validateReference = validateReference;
        }

        public bool AllowElement(Element elem)
        {
            return _validateElement(elem);
        }

        public bool AllowReference(Reference reference, XYZ position)
        {
            if (_validateReference == null) return true;
            return _validateReference.Invoke(reference);
        }
    }

    /// <summary>Só blocos (família com "TBL" no nome).</summary>
    public class BlocoSelectionFilter : ISelectionFilter
    {
        public BlocoSelectionFilter() { }
        public bool AllowElement(Element elem) => elem.Name.Contains("TBL");
        public bool AllowReference(Reference reference, XYZ position) => true;
    }
}
