using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Revit.Application;
using JFSForge.Revit.ExternalEventHandlers;
using JFSForge.UI.Windows;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// "Aço Horizontal Geral": abre a janela "Armador de Paredes" (modeless) com todas as paredes do modelo: casos por
    /// altura (cards) com cintas, vergas/contravergas e referência de detalhamento próprias, e processamento por caso ou
    /// de todos. O cálculo fica em Services/ArmadorDeParedes (ArmadorDeParedesMotor); as ações no Revit, no
    /// ArmadorDeParedesHandler.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    public class ArmadorDeParedes : IExternalCommand
    {
        /// <summary>Uma janela só para os dois botões (Geral e Seleção).</summary>
        private static readonly JanelaUnica<ArmadorDeParedesHandler> Janela = new("o Armador de Paredes");

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements) =>
            Abrir(commandData, ref message, selecionar: null);

        /// <summary>
        /// Abre a janela (ou traz de volta a que está aberta, no modo em que está). Com <paramref name="selecionar"/>,
        /// pede as paredes antes e a janela abre no modo Seleção, só com elas.
        /// </summary>
        internal static Result Abrir(ExternalCommandData commandData, ref string message, Func<UIDocument, IReadOnlyList<ElementId>>? selecionar) =>
            Janela.Mostrar(commandData, ref message, (dono, handler, evento) =>
            {
                if (selecionar != null)
                    handler.Selecao = selecionar(commandData.Application.ActiveUIDocument);
                return CriarJanela(dono, handler, evento);
            });

        /// <summary>
        /// Lote (docs/fluxo-por-lote.md): abre no modo Seleção só com os representantes do lote; ao processar, o handler
        /// devolve as paredes ao lote, que replica. Se a janela já está aberta, ela só volta para a frente.
        /// </summary>
        internal static void AbrirParaLote(UIApplication aplicacao, IReadOnlyList<ElementId> paredes) =>
            Janela.Mostrar(aplicacao, (dono, handler, evento) =>
            {
                handler.Selecao = paredes;
                return CriarJanela(dono, handler, evento);
            }, out _);

        private static ReactWindow CriarJanela(IntPtr dono, ArmadorDeParedesHandler handler, ExternalEvent evento)
        {
            var janela = new ReactWindow("index.html#/armador-de-paredes", largura: 1080, altura: 780, tamanhoFixo: false, donoHandle: dono);
            janela.MensagemRecebida += mensagemJson =>
            {
                if (handler.Preparar(mensagemJson))
                    evento.Raise();
            };
            janela.Closed += (_, _) =>
            {
                handler.PrepararFechamento(); // tira as cores das paredes e grava o estado no projeto
                evento.Raise();
            };
            return janela;
        }
    }
}
