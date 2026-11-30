using System.Text.Json;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Revit.Application;
using JFSForge.Revit.Services.PrimeiraFiada;
using JFSForge.UI.Windows;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// Janela "Configurações da 1ª fiada" (D9). A janela é modal: enquanto ela está aberta o comando continua em execução,
    /// então as gravações no projeto (transação) acontecem direto, sem evento externo.
    /// Mensagens: janela → "pronto" | "salvar" (destino projeto/meuPadrao) | "removerDoProjeto" | "fechar";
    /// Revit → "carregar" | "salvo" | "removido" | "erro".
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    internal class ConfigurarPrimeiraFiadaCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            if (!ControleExpiracao.EstaValido())
            {
                TaskDialog.Show("JFS Forge - Versão Expirada", ControleExpiracao.ObterMensagemExpiracao());
                return Result.Failed;
            }

            var documento = commandData.Application.ActiveUIDocument.Document;

            try
            {
                var janela = new ReactWindow("index.html#/configuracoes-primeira-fiada", largura: 1080, altura: 760, tamanhoFixo: false,
                    donoHandle: commandData.Application.MainWindowHandle);
                janela.MensagemRecebida += mensagemJson => ProcessarMensagem(janela, documento, mensagemJson);
                janela.ShowDialog();
                return Result.Succeeded;
            }
            catch (Exception erro)
            {
                message = erro.Message;
                TaskDialog.Show("JFS Forge - Erro", $"Não foi possível abrir as configurações:\n{erro.Message}");
                return Result.Failed;
            }
        }

        private static void ProcessarMensagem(ReactWindow janela, Document documento, string mensagemJson)
        {
            using var mensagem = JsonDocument.Parse(mensagemJson);
            var raiz = mensagem.RootElement;

            try
            {
                switch (raiz.GetProperty("tipo").GetString())
                {
                    case "pronto":
                        EnviarCarregar(janela, documento);
                        break;

                    case "salvar":
                        Salvar(janela, documento, raiz.GetProperty("destino").GetString(), raiz.GetProperty("configuracao").GetRawText());
                        break;

                    case "removerDoProjeto":
                        RepositorioDeConfiguracao.RemoverDoProjeto(documento);
                        var efetiva = RepositorioDeConfiguracao.Carregar(documento);
                        janela.EnviarMensagemParaReact(new
                        {
                            tipo = "removido",
                            configuracao = ParaElementoJson(efetiva.Configuracao),
                            origem = efetiva.Origem.ToString(),
                            temNoProjeto = false,
                            temMeuPadrao = RepositorioDeConfiguracao.ExisteMeuPadrao(),
                        });
                        break;

                    case "fechar":
                        janela.Close();
                        break;
                }
            }
            catch (Exception erro)
            {
                janela.EnviarMensagemParaReact(new { tipo = "erro", mensagem = erro.Message });
            }
        }

        private static void EnviarCarregar(ReactWindow janela, Document documento)
        {
            var carregada = RepositorioDeConfiguracao.Carregar(documento);

            janela.EnviarMensagemParaReact(new
            {
                tipo = "carregar",
                configuracao = ParaElementoJson(carregada.Configuracao),
                fabrica = ParaElementoJson(ConfiguracaoPrimeiraFiada.Fabrica()),
                origem = carregada.Origem.ToString(),
                temNoProjeto = RepositorioDeConfiguracao.ProjetoTemConfiguracao(documento),
                temMeuPadrao = RepositorioDeConfiguracao.ExisteMeuPadrao(),
                nomeDoProjeto = documento.Title,
                metadados = CamposDaConfiguracao.Metadados(),
                avisos = carregada.Avisos,
            });
        }

        /// <summary>Valida no Core (faixas, peças ausentes) antes de gravar e devolve à janela o que foi gravado de fato.</summary>
        private static void Salvar(ReactWindow janela, Document documento, string? destino, string configuracaoJson)
        {
            var leitura = ConfiguracaoSerializador.DeJson(configuracaoJson);

            if (destino == "projeto")
                RepositorioDeConfiguracao.SalvarNoProjeto(documento, leitura.Configuracao);
            else
                RepositorioDeConfiguracao.SalvarComoMeuPadrao(leitura.Configuracao);

            var emUso = RepositorioDeConfiguracao.Carregar(documento);
            janela.EnviarMensagemParaReact(new
            {
                tipo = "salvo",
                destino,
                configuracao = ParaElementoJson(leitura.Configuracao),
                origem = emUso.Origem.ToString(),
                temNoProjeto = RepositorioDeConfiguracao.ProjetoTemConfiguracao(documento),
                temMeuPadrao = RepositorioDeConfiguracao.ExisteMeuPadrao(),
                correcoes = leitura.Avisos,
            });
        }

        /// <summary>O JSON do Core (Newtonsoft) como elemento, para ir dentro da mensagem sem mudar o formato.</summary>
        private static JsonElement ParaElementoJson(ConfiguracaoPrimeiraFiada configuracao)
        {
            using var documento = JsonDocument.Parse(ConfiguracaoSerializador.ParaJson(configuracao));
            return documento.RootElement.Clone();
        }
    }
}
