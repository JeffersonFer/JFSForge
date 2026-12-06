using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Revit.Application;
using JFSForge.Revit.ExternalEventHandlers;
using JFSForge.UI.Windows;
using System.Text.Json;

namespace JFSForge.Revit.Commands
{
    /// <summary>Abre a janela "Renumerador" (modeless): renumera as elevações na ordem em que são selecionadas.</summary>
    [Transaction(TransactionMode.Manual)]
    public class RenumeradorCommand : IExternalCommand
    {
        private static readonly JanelaUnica<RenumeradorDeElevacoesHandler> Janela = new("o Renumerador");

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements) =>
            Janela.Mostrar(commandData, ref message, (dono, handler, evento) =>
            {
                // Altura medida para o conteúdo caber sem rolagem (cabeçalho + 2 grupos + rodapé).
                var janela = new ReactWindow("index.html#/renumerador", largura: 640, altura: 715, tamanhoFixo: true, donoHandle: dono);
                janela.MensagemRecebida += mensagemJson => ProcessarMensagemDoReact(handler, evento, mensagemJson);
                return janela;
            });

        private static void ProcessarMensagemDoReact(RenumeradorDeElevacoesHandler handler, ExternalEvent evento, string mensagemJson)
        {
            using var documento = JsonDocument.Parse(mensagemJson);
            var raiz = documento.RootElement;

            switch (raiz.GetProperty("tipo").GetString())
            {
                case "selecionar":
                    handler.Acao = "selecionar";
                    break;
                case "processar":
                    handler.Acao = "processar";
                    handler.Prefixo = raiz.GetProperty("prefixo").GetString() ?? "PAR";
                    handler.ValorInicial = raiz.GetProperty("valorInicial").GetString() ?? "1";
                    break;
                default:
                    return;
            }

            evento.Raise();
        }
    }
}
