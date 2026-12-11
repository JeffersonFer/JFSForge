using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Revit.Application;
using JFSForge.Revit.ExternalEventHandlers;
using JFSForge.UI.Windows;
using System.Text.Json;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// Abre a janela "Acompanhar" (modeless): liga/desliga os blocos em uso (entre nós e pontas soltas) e
    /// registra o quantitativo de blocos do modelo ao longo do tempo, gravado no projeto (Extensible Storage).
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    public class AcompanharCommand : IExternalCommand
    {
        private static readonly JanelaUnica<AcompanharHandler> Janela = new("o Acompanhar");

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements) =>
            Janela.Mostrar(commandData, ref message, (dono, handler, evento) =>
            {
                var janela = new ReactWindow("index.html#/acompanhar", largura: 900, altura: 720, tamanhoFixo: false, donoHandle: dono);
                janela.MensagemRecebida += mensagemJson => ProcessarMensagemDoReact(handler, evento, mensagemJson);
                return janela;
            });

        private static void ProcessarMensagemDoReact(AcompanharHandler handler, ExternalEvent evento, string mensagemJson)
        {
            using var documento = JsonDocument.Parse(mensagemJson);
            var raiz = documento.RootElement;
            var tipo = raiz.GetProperty("tipo").GetString();

            switch (tipo)
            {
                case "carregar":
                case "atualizar":
                case "limpar":
                case "lerParede":
                case "lerParedes":
                    handler.Acao = tipo;
                    break;
                case "alternarUso":
                    handler.Acao = tipo;
                    handler.Linha = raiz.GetProperty("linha").GetString();
                    handler.Comprimento = raiz.GetProperty("comprimento").GetInt32();
                    handler.Campo = raiz.GetProperty("campo").GetString();
                    handler.Ligado = raiz.GetProperty("ligado").GetBoolean();
                    break;
                case "configAberturas":
                    handler.Acao = tipo;
                    handler.Campo = raiz.GetProperty("campo").GetString();
                    handler.Ligado = raiz.GetProperty("ligado").GetBoolean();
                    break;
                case "configDeslocamentoDoT":
                    handler.Acao = tipo;
                    handler.Linha = raiz.GetProperty("linha").GetString();
                    handler.Valor = raiz.GetProperty("valor").GetDouble();
                    break;
                case "abrirLeitura":
                    handler.Acao = tipo;
                    handler.Arquivo = raiz.GetProperty("arquivo").GetString();
                    break;
                default:
                    return;
            }

            evento.Raise();
        }
    }
}
