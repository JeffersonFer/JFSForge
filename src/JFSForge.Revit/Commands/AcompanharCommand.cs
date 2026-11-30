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
        private static ReactWindow? _janelaAberta;
        private static ExternalEvent? _externalEvent;
        private static AcompanharHandler? _handler;

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            try
            {
                if (!ControleExpiracao.EstaValido())
                {
                    TaskDialog.Show("JFS Forge - Versão Expirada", ControleExpiracao.ObterMensagemExpiracao());
                    return Result.Failed;
                }

                // Já aberta: só traz para frente (janela única).
                if (_janelaAberta != null && _janelaAberta.IsLoaded)
                {
                    _janelaAberta.Activate();
                    return Result.Succeeded;
                }

                _handler = new AcompanharHandler();
                _externalEvent = ExternalEvent.Create(_handler);

                _janelaAberta = new ReactWindow("index.html#/acompanhar", largura: 900, altura: 720, tamanhoFixo: false,
                    donoHandle: commandData.Application.MainWindowHandle);
                _handler.Janela = _janelaAberta;

                _janelaAberta.MensagemRecebida += ProcessarMensagemDoReact;
                _janelaAberta.Closed += (s, e) => _janelaAberta = null;
                _janelaAberta.Show();

                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                TaskDialog.Show("JFS Forge - Erro", $"Não foi possível abrir o Acompanhar:\n{ex.Message}");
                return Result.Failed;
            }
        }

        private void ProcessarMensagemDoReact(string mensagemJson)
        {
            using var documento = JsonDocument.Parse(mensagemJson);
            var raiz = documento.RootElement;
            var tipo = raiz.GetProperty("tipo").GetString();

            if (tipo == "carregar")
            {
                _handler!.Acao = "carregar";
                _externalEvent!.Raise();
            }
            else if (tipo == "atualizar")
            {
                _handler!.Acao = "atualizar";
                _externalEvent!.Raise();
            }
            else if (tipo == "limpar")
            {
                _handler!.Acao = "limpar";
                _externalEvent!.Raise();
            }
            else if (tipo == "alternarUso")
            {
                _handler!.Acao = "alternarUso";
                _handler.Linha = raiz.GetProperty("linha").GetString();
                _handler.Comprimento = raiz.GetProperty("comprimento").GetInt32();
                _handler.Campo = raiz.GetProperty("campo").GetString();
                _handler.Ligado = raiz.GetProperty("ligado").GetBoolean();
                _externalEvent!.Raise();
            }
        }
    }
}
