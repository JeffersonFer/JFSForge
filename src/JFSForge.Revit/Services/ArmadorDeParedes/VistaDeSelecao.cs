using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace JFSForge.Revit.Services.ArmadorDeParedes
{
    /// <summary>
    /// Vista 3D própria do Armador para as seleções da janela: mostra só o que interessa (paredes, ou os blocos de
    /// uma parede), deixa o usuário selecionar e depois volta para a vista em que ele estava, sem o isolamento.
    /// </summary>
    internal static class VistaDeSelecao
    {
        private const string NomeDaVista = "JFS Forge · Armador de Paredes";

        /// <summary>Isola os elementos na vista 3D do Armador, roda a seleção e volta à vista anterior (mesmo se cancelada).</summary>
        public static T Selecionar<T>(UIDocument uidoc, ICollection<ElementId> isolar, Func<T> selecao)
        {
            var doc = uidoc.Document;
            var visiveis = isolar.Where(id => doc.GetElement(id) != null).ToList();
            if (visiveis.Count == 0)
                return selecao();

            var anterior = uidoc.ActiveView;
            var vista = Vista3D(doc);

            using (var transacao = new Transaction(doc, "Armador de Paredes · isolar para selecionar"))
            {
                transacao.Start();
                vista.DisableTemporaryViewMode(TemporaryViewMode.TemporaryHideIsolate);
                vista.IsolateElementsTemporary(visiveis);
                transacao.Commit();
            }

            try
            {
                uidoc.ActiveView = vista;
                uidoc.ShowElements(visiveis);
                return selecao();
            }
            finally
            {
                if (anterior != null && anterior.IsValidObject && anterior.Id != vista.Id)
                    uidoc.ActiveView = anterior;

                using var transacao = new Transaction(doc, "Armador de Paredes · tirar isolamento");
                transacao.Start();
                vista.DisableTemporaryViewMode(TemporaryViewMode.TemporaryHideIsolate);
                transacao.Commit();
            }
        }

        /// <summary>A parede mais longa do caso: a que mostra mais blocos de cada cinta.</summary>
        public static Wall? ParedeRepresentativa(IEnumerable<Wall> paredes) =>
            paredes.OrderByDescending(parede => (parede.Location as LocationCurve)?.Curve.Length ?? 0).FirstOrDefault();

        private static View3D Vista3D(Document doc)
        {
            var existente = new FilteredElementCollector(doc)
                .OfClass(typeof(View3D))
                .Cast<View3D>()
                .FirstOrDefault(vista => !vista.IsTemplate && vista.Name == NomeDaVista);
            if (existente != null)
                return existente;

            var tipo = new FilteredElementCollector(doc)
                .OfClass(typeof(ViewFamilyType))
                .Cast<ViewFamilyType>()
                .First(tipoDeVista => tipoDeVista.ViewFamily == ViewFamily.ThreeDimensional);

            using var transacao = new Transaction(doc, "Armador de Paredes · criar vista 3D");
            transacao.Start();
            var vista = View3D.CreateIsometric(doc, tipo.Id);
            vista.Name = NomeDaVista;
            vista.DetailLevel = ViewDetailLevel.Fine;
            transacao.Commit();
            return vista;
        }
    }
}
