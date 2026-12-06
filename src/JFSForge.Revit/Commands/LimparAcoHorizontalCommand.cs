using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Revit.Application;
using JFSForge.Revit.Services.ArmadorDeParedes;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// "Limpar Aço Horizontal": o mesmo "Limpar armações" da janela do Armador, sem abri-la. Pede as paredes (ou usa as
    /// já selecionadas), confirma e apaga o aço horizontal delas, pondo SP_CANALETA = 0 nos blocos. Parede com aço em
    /// grupo fica de fora. Um Ctrl+Z desfaz.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    public class LimparAcoHorizontalCommand : IExternalCommand
    {
        private const string Titulo = "JFS Forge - Limpar Aço Horizontal";

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            if (!ControleExpiracao.EstaValido())
            {
                TaskDialog.Show("JFS Forge - Versão Expirada", ControleExpiracao.ObterMensagemExpiracao());
                return Result.Failed;
            }

            var uidoc = commandData.Application.ActiveUIDocument;
            if (uidoc == null)
            {
                message = "Abra um projeto para limpar o aço horizontal.";
                return Result.Failed;
            }
            var doc = uidoc.Document;

            IReadOnlyList<ElementId> ids;
            try
            {
                ids = SelecaoDeParedes.Pedir(uidoc, "limpar");
            }
            catch (Exception ex) when (ex is OperationCanceledException or Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                return Result.Cancelled;
            }

            var paredes = ids.Select(doc.GetElement).OfType<Wall>().ToList();
            var confirmacao = new TaskDialog(Titulo)
            {
                MainInstruction = $"Limpar o aço horizontal de {Contar(paredes.Count, "parede", "paredes")}?",
                MainContent = "Apaga todo o aço horizontal (cintas, vergas, contravergas e lintéis) das paredes e põe " +
                              "SP_CANALETA = 0 nos blocos delas. Paredes com aço dentro de grupo ficam como estão.\n\nCtrl+Z desfaz.",
                CommonButtons = TaskDialogCommonButtons.Yes | TaskDialogCommonButtons.No,
                DefaultButton = TaskDialogResult.No,
            };
            if (confirmacao.Show() != TaskDialogResult.Yes)
                return Result.Cancelled;

            try
            {
                var resultado = LimpadorDeParedes.Limpar(doc, paredes);
                TaskDialog.Show(Titulo, Resumo(paredes.Count, resultado));
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                TaskDialog.Show(Titulo, $"Não foi possível limpar:\n{ex.Message}");
                return Result.Failed;
            }
        }

        private static string Resumo(int paredes, ResultadoDaLimpeza resultado)
        {
            var linhas = new List<string>
            {
                $"{Contar(paredes - resultado.Impedidas.Count, "parede limpa", "paredes limpas")}: " +
                $"{Contar(resultado.AcosApagados, "barra apagada", "barras apagadas")} e " +
                $"{Contar(resultado.BlocosDesmarcados, "bloco", "blocos")} com SP_CANALETA = 0.",
            };
            if (resultado.BlocosEmGrupo > 0)
                linhas.Add($"{Contar(resultado.BlocosEmGrupo, "bloco", "blocos")} em grupo: desmarque a canaleta à mão.");
            linhas.AddRange(resultado.Erros);
            linhas.Add("Com a janela do Armador aberta, os casos não ficam sabendo da limpeza: processe-os de novo se for armar.");
            return string.Join("\n\n", linhas);
        }

        private static string Contar(int quantidade, string singular, string plural) =>
            $"{quantidade} {(quantidade == 1 ? singular : plural)}";
    }
}
