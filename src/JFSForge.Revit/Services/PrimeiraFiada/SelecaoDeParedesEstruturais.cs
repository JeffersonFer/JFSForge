using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using JFSForge.Revit.Domain;
using JFSForge.Revit.Domain.SelectionFilters;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>
    /// Seleção obrigatória de paredes estruturais (D1), comum aos comandos de fiada: usa as já selecionadas ou pede para
    /// selecionar. Nunca cai para "todas as paredes".
    /// </summary>
    internal static class SelecaoDeParedesEstruturais
    {
        /// <summary>Paredes escolhidas, ou null se cancelado / nada selecionado (já avisou o usuário).</summary>
        public static List<Wall>? Obter(UIDocument documentoDaInterface, string tituloDoComando, string pedidoDeSelecao)
        {
            var documento = documentoDaInterface.Document;

            var jaSelecionadas = documentoDaInterface.Selection.GetElementIds()
                .Select(documento.GetElement)
                .Where(elemento => elemento != null && RevitElementoIdentificador.IsParedeEstrutural(elemento))
                .Cast<Wall>()
                .ToList();

            if (jaSelecionadas.Count > 0)
                return jaSelecionadas;

            try
            {
                var escolhidas = documentoDaInterface.Selection
                    .PickObjects(ObjectType.Element, new ParedeEstruturalFilter(), pedidoDeSelecao)
                    .Select(referencia => documento.GetElement(referencia))
                    .OfType<Wall>()
                    .ToList();

                if (escolhidas.Count > 0)
                    return escolhidas;
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                // Seleção cancelada: cai no aviso abaixo.
            }

            TaskDialog.Show(tituloDoComando, "Nenhuma parede estrutural selecionada. O comando não fez nada.");
            return null;
        }
    }
}
