using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Revit.Application;
using JFSForge.Revit.ExternalEventHandlers;
using JFSForge.UI.Windows;
using System.Text.Json;

namespace JFSForge.Revit.Commands
{
    /// <summary>Abre a janela "Aplicador de Tags" (modeless): aplica as tags escolhidas (janela, porta, barra horizontal, viga, pilar) nas vistas.</summary>
    [Transaction(TransactionMode.Manual)]
    public class AplicadorDeTagsCommand : IExternalCommand
    {
        private static readonly JanelaUnica<AplicadorDeTagsHandler> Janela = new("o Aplicador de Tags");

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements) =>
            Janela.Mostrar(commandData, ref message, (dono, handler, evento) =>
            {
                var janela = new ReactWindow("index.html#/aplicador-de-tags", largura: 900, altura: 560, tamanhoFixo: true, donoHandle: dono);
                janela.MensagemRecebida += mensagemJson => ProcessarMensagemDoReact(handler, evento, mensagemJson);
                return janela;
            });

        private static void ProcessarMensagemDoReact(AplicadorDeTagsHandler handler, ExternalEvent evento, string mensagemJson)
        {
            using var documento = JsonDocument.Parse(mensagemJson);
            var raiz = documento.RootElement;

            if (raiz.GetProperty("tipo").GetString() != "aplicar-tags")
                return;

            handler.TipoDeVista = raiz.GetProperty("tipoDeVista").GetString() ?? string.Empty;
            handler.ApenasVistaAtiva = raiz.GetProperty("apenasVistaAtiva").GetBoolean();
            handler.TagJanelaAtiva = raiz.GetProperty("tagJanela").GetBoolean();
            handler.TagPortaAtiva = raiz.GetProperty("tagPorta").GetBoolean();
            handler.TagBarraHorizontalAtiva = raiz.GetProperty("tagBarraHorizontal").GetBoolean();
            handler.TagVigaAtiva = raiz.GetProperty("tagViga").GetBoolean();
            handler.TagPilarAtiva = raiz.GetProperty("tagPilar").GetBoolean();
            evento.Raise();
        }
    }
}
