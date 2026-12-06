using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using JFSForge.Revit.Commands;

namespace JFSForge.Revit.Services.ArmadorDeParedes
{
    /// <summary>Paredes do Armador escolhidas no Revit, para os botões que agem numa seleção (armar, limpar).</summary>
    internal static class SelecaoDeParedes
    {
        /// <summary>
        /// Paredes do comentário de tipo do Armador: as já selecionadas no Revit ou, se nenhuma, as que o usuário
        /// escolher. Esc ou nenhuma escolhida: OperationCanceledException.
        /// </summary>
        /// <param name="acao">Completa o pedido ao usuário: "Selecione as paredes a {acao}".</param>
        public static IReadOnlyList<ElementId> Pedir(UIDocument uidoc, string acao)
        {
            var doc = uidoc.Document;
            var comentario = RepositorioDoArmador.ComentarioDasParedes(RepositorioDoArmador.Carregar(doc));
            bool EhDoArmador(Element elemento) => elemento is Wall parede && DescritorDeParedes.TemComentario(parede, comentario);

            var jaSelecionadas = uidoc.Selection.GetElementIds()
                .Where(id => doc.GetElement(id) is { } elemento && EhDoArmador(elemento))
                .ToList();
            if (jaSelecionadas.Count > 0)
                return jaSelecionadas;

            var escolhidas = uidoc.Selection.PickObjects(ObjectType.Element, new ElementSelectionFilter(EhDoArmador),
                    $"Selecione as paredes a {acao} (comentário de tipo \"{comentario}\") e clique em Concluir")
                .Select(referencia => referencia.ElementId)
                .Distinct()
                .ToList();

            if (escolhidas.Count == 0)
                throw new OperationCanceledException("Nenhuma parede selecionada.");
            return escolhidas;
        }
    }
}
