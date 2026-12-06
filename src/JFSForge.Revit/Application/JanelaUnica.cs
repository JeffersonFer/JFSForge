using Autodesk.Revit.UI;
using JFSForge.UI.Windows;

namespace JFSForge.Revit.Application
{
    /// <summary>Handler de ExternalEvent que responde a uma janela React (envia mensagens para ela).</summary>
    internal interface IHandlerDeJanela : IExternalEventHandler
    {
        /// <summary>A janela aberta; null depois que ela fecha.</summary>
        ReactWindow? Janela { get; set; }
    }

    /// <summary>
    /// Janela React modeless de um comando, uma só por vez: clicar de novo no botão do ribbon traz de volta a janela
    /// aberta (mesmo minimizada) em vez de abrir outra. Cada abertura ganha um handler e um ExternalEvent novos.
    /// </summary>
    /// <remarks>Guarde uma instância estática por comando: <c>private static readonly JanelaUnica&lt;H&gt; Janela = new(...)</c>.</remarks>
    internal sealed class JanelaUnica<THandler> where THandler : class, IHandlerDeJanela, new()
    {
        private readonly string _nomeDaFerramenta;
        private ReactWindow? _aberta;

        // Só guardado, nunca lido: fica vivo até a próxima abertura, para um pedido feito ao fechar a janela (ex.:
        // gravar o estado) ainda rodar.
#pragma warning disable CS0414
        private ExternalEvent? _evento;
#pragma warning restore CS0414

        /// <param name="nomeDaFerramenta">Como aparece na mensagem de erro ("o Renumerador", "a Ferramenta X").</param>
        public JanelaUnica(string nomeDaFerramenta) => _nomeDaFerramenta = nomeDaFerramenta;

        /// <summary>Abre a janela, ou traz de volta a que já está aberta. Use no Execute do comando.</summary>
        /// <param name="criar">
        /// Cria a janela (dono = janela principal do Revit) e liga as mensagens dela ao handler/evento. O handler já
        /// recebe a janela; o evento só deve ser disparado depois do handler preparado. Pode pedir algo ao usuário antes
        /// (ex.: uma seleção): OperationCanceledException (Esc) cancela o comando sem mensagem.
        /// </param>
        public Result Mostrar(ExternalCommandData dados, ref string message, Func<IntPtr, THandler, ExternalEvent, ReactWindow> criar)
        {
            if (!ControleExpiracao.EstaValido())
            {
                TaskDialog.Show("JFS Forge - Versão Expirada", ControleExpiracao.ObterMensagemExpiracao());
                return Result.Failed;
            }

            if (_aberta != null)
            {
                _aberta.TrazerParaFrente();
                return Result.Succeeded;
            }

            try
            {
                var handler = new THandler();
                var evento = ExternalEvent.Create(handler);
                var janela = criar(dados.Application.MainWindowHandle, handler, evento);

                handler.Janela = janela;
                janela.Closed += (_, _) =>
                {
                    handler.Janela = null;
                    if (ReferenceEquals(_aberta, janela))
                        _aberta = null;
                };

                _evento = evento;
                _aberta = janela;
                janela.Show();
                return Result.Succeeded;
            }
            catch (Exception ex) when (ex is OperationCanceledException or Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                // O usuário cancelou um passo antes da janela (ex.: a seleção de paredes, com Esc).
                return Result.Cancelled;
            }
            catch (Exception ex)
            {
                _aberta = null;
                message = ex.Message;
                TaskDialog.Show("JFS Forge - Erro", $"Não foi possível abrir {_nomeDaFerramenta}:\n{ex.Message}");
                return Result.Failed;
            }
        }
    }
}
