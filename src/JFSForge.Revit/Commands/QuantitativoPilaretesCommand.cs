using System.Text.Json;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Revit.Application;
using JFSForge.UI.Windows;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// Janela "Quantitativo de Pilaretes": configura os grupos (MINIMO/VARIA), cores, vínculo de vistas, a tabela por
    /// bitola (avançado) e dispara os quantitativos real e simulado.
    /// Por enquanto a tela é o front (dados de exemplo no React); a persistência (Extensible Storage) e os cálculos
    /// entram depois. Mensagens: janela → "fechar"; Revit → (ainda nenhuma).
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    public class QuantitativoPilaretesCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            if (!ControleExpiracao.EstaValido())
            {
                TaskDialog.Show("JFS Forge - Versão Expirada", ControleExpiracao.ObterMensagemExpiracao());
                return Result.Failed;
            }

            try
            {
                var janela = new ReactWindow("index.html#/quantitativo-pilaretes", largura: 1080, altura: 760, tamanhoFixo: false,
                    donoHandle: commandData.Application.MainWindowHandle);
                janela.MensagemRecebida += mensagemJson => ProcessarMensagem(janela, mensagemJson);
                janela.ShowDialog();
                return Result.Succeeded;
            }
            catch (Exception erro)
            {
                message = erro.Message;
                TaskDialog.Show("JFS Forge - Erro", $"Não foi possível abrir o Quantitativo de Pilaretes:\n{erro.Message}");
                return Result.Failed;
            }
        }

        private static void ProcessarMensagem(ReactWindow janela, string mensagemJson)
        {
            using var mensagem = JsonDocument.Parse(mensagemJson);
            if (mensagem.RootElement.TryGetProperty("tipo", out var tipo) && tipo.GetString() == "fechar")
                janela.Dispatcher.Invoke(janela.Close);
        }
    }
}
