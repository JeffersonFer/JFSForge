using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;

namespace JFSForge.Revit.Services.Elevacoes
{
    /// <summary>
    /// O que o usuário escolhe no Revit para as operações de elevação: paredes, marcadores e as elevações
    /// selecionadas. Esc numa escolha obrigatória lança OperationCanceledException (quem chama trata).
    /// </summary>
    internal static class SelecaoDeElevacoes
    {
        public static Wall EscolherParede(UIDocument uidoc, string instrucao) =>
            (Wall)uidoc.Document.GetElement(uidoc.Selection.PickObject(ObjectType.Element, new FiltroDeParede(), instrucao));

        /// <summary>Pede as paredes alinhadas com a referência (as de <paramref name="fora"/> não podem). Esc sem nenhuma = nenhuma.</summary>
        public static List<long> EscolherConexoes(UIDocument uidoc, Wall referencia, IEnumerable<long> fora)
        {
            try
            {
                return uidoc.Selection.PickObjects(ObjectType.Element, new FiltroDeParedeAlinhada(referencia, fora),
                        "Selecione as paredes alinhadas que entram na mesma elevação (Concluir; Esc para nenhuma)")
                    .Select(escolhida => escolhida.ElementId.Value)
                    .ToList();
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                return new List<long>();
            }
        }

        public static ElevationMarker EscolherMarcador(UIDocument uidoc, string instrucao) =>
            (ElevationMarker)uidoc.Document.GetElement(uidoc.Selection.PickObject(ObjectType.Element, new FiltroDeMarcador(), instrucao));

        /// <summary>
        /// As elevações selecionadas no Revit (vistas no navegador ou marcadores); sem seleção, a vista ativa se for uma
        /// elevação; senão, os marcadores escolhidos agora.
        /// </summary>
        public static List<ViewSection> ElevacoesEscolhidas(UIDocument uidoc)
        {
            var doc = uidoc.Document;
            var vistas = ServicoDeElevacoes.ElevacoesDe(doc, uidoc.Selection.GetElementIds());
            if (vistas.Count == 0 && uidoc.ActiveView is ViewSection { ViewType: ViewType.Elevation } ativa)
                vistas.Add(ativa);
            if (vistas.Count > 0)
                return vistas;

            var marcadores = uidoc.Selection.PickObjects(ObjectType.Element, new FiltroDeMarcador(),
                "Selecione os marcadores das elevações para ajustar o crop (Concluir)");
            return ServicoDeElevacoes.ElevacoesDe(doc, marcadores.Select(marcador => marcador.ElementId));
        }

        private sealed class FiltroDeParede : ISelectionFilter
        {
            public bool AllowElement(Element elemento) => elemento is Wall { Location: LocationCurve };
            public bool AllowReference(Reference reference, XYZ position) => false;
        }

        /// <summary>Só deixa escolher paredes alinhadas com a referência e que não estão de fora.</summary>
        private sealed class FiltroDeParedeAlinhada : ISelectionFilter
        {
            private readonly Wall _referencia;
            private readonly HashSet<long> _fora;

            public FiltroDeParedeAlinhada(Wall referencia, IEnumerable<long> fora)
            {
                _referencia = referencia;
                _fora = new HashSet<long>(fora) { referencia.Id.Value };
            }

            public bool AllowElement(Element elemento) =>
                elemento is Wall parede && !_fora.Contains(parede.Id.Value) && EixoDaParede.MotivoParaNaoAlinhar(_referencia, parede) == null;

            public bool AllowReference(Reference reference, XYZ position) => false;
        }

        private sealed class FiltroDeMarcador : ISelectionFilter
        {
            public bool AllowElement(Element elemento) => elemento is ElevationMarker;
            public bool AllowReference(Reference reference, XYZ position) => false;
        }
    }
}
