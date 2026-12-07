using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Core.Elevacoes;
using JFSForge.Revit.Application;
using JFSForge.Revit.ExternalEventHandlers;
using JFSForge.UI.Windows;
using System.Text.Json;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// Abre a janela "Gerenciador de Elevações" (modeless): todo o gerenciamento das elevações do projeto — conjuntos de
    /// paredes alinhadas representadas por uma elevação, guardados no projeto; criar, vincular, crop, limpar e renumerar.
    /// Os atalhos do ribbon (<see cref="AtalhoDeElevacoes"/>) fazem as mesmas operações sem abrir a janela.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    public class GerenciadorDeElevacoesCommand : IExternalCommand
    {
        private static readonly JanelaUnica<GerenciadorDeElevacoesHandler> Janela = new("o Gerenciador de Elevações");

        /// <summary>Se o Gerenciador está aberto, faz ele reler o projeto (depois que um atalho do ribbon mudou as elevações).</summary>
        internal static void AtualizarJanelaAberta() => Janela.PedirSeAberta(handler => handler.Acao = "carregar");

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements) =>
            Janela.Mostrar(commandData, ref message, (dono, handler, evento) =>
            {
                var janela = new ReactWindow("index.html#/gerenciador-de-elevacoes", largura: 980, altura: 720, tamanhoFixo: false, donoHandle: dono);
                janela.MensagemRecebida += mensagemJson => ProcessarMensagemDoReact(handler, evento, mensagemJson);
                return janela;
            });

        private static void ProcessarMensagemDoReact(GerenciadorDeElevacoesHandler handler, ExternalEvent evento, string mensagemJson)
        {
            using var documento = JsonDocument.Parse(mensagemJson);
            var raiz = documento.RootElement;
            var tipo = raiz.GetProperty("tipo").GetString() ?? string.Empty;

            handler.Acao = tipo;
            handler.Conjunto = raiz.TryGetProperty("conjunto", out var conjunto) ? conjunto.GetString() : null;
            handler.Conjuntos = raiz.TryGetProperty("conjuntos", out var conjuntos) && conjuntos.ValueKind == JsonValueKind.Array
                ? conjuntos.EnumerateArray().Select(item => item.GetString() ?? string.Empty).ToList()
                : new List<string>();
            handler.Parede = raiz.TryGetProperty("parede", out var parede) && parede.ValueKind == JsonValueKind.Number ? parede.GetInt64() : 0;
            handler.Elevacao = raiz.TryGetProperty("elevacao", out var elevacao) && elevacao.ValueKind == JsonValueKind.Number ? elevacao.GetInt64() : 0;
            handler.Elevacoes = raiz.TryGetProperty("elevacoes", out var elevacoes) && elevacoes.ValueKind == JsonValueKind.Array
                ? elevacoes.EnumerateArray().Select(item => item.GetInt64()).ToList()
                : new List<long>();
            handler.CriarElevacao = raiz.TryGetProperty("criarElevacao", out var criar) && criar.ValueKind == JsonValueKind.True;
            handler.Margens = raiz.TryGetProperty("margens", out var margens)
                ? new MargensDoCrop
                {
                    LateralCm = margens.GetProperty("lateralCm").GetDouble(),
                    SuperiorCm = margens.GetProperty("superiorCm").GetDouble(),
                    InferiorCm = margens.GetProperty("inferiorCm").GetDouble(),
                }
                : null;
            handler.Prefixos = raiz.TryGetProperty("prefixos", out var prefixos) && prefixos.ValueKind == JsonValueKind.Object
                ? prefixos.EnumerateObject().ToDictionary(item => item.Name, item => item.Value.GetString() ?? string.Empty)
                : null;
            handler.Categorias = raiz.TryGetProperty("categorias", out var categorias) && categorias.ValueKind == JsonValueKind.Array
                ? categorias.EnumerateArray().Select(item => new CategoriaDeParede
                {
                    Id = item.GetProperty("id").GetString() ?? string.Empty,
                    Nome = item.GetProperty("nome").GetString() ?? string.Empty,
                    Comentario = item.GetProperty("comentario").GetString() ?? string.Empty,
                    Incluir = item.GetProperty("incluir").GetBoolean(),
                }).ToList()
                : null;

            handler.Formato = raiz.TryGetProperty("formato", out var formato) && formato.ValueKind == JsonValueKind.Number ? formato.GetInt64() : 0;
            handler.Folha = raiz.TryGetProperty("folha", out var folha) && folha.ValueKind == JsonValueKind.Number ? folha.GetInt64() : 0;
            // Os mesmos nomes da classe, em camelCase (a folha inicial e os formatos não vêm: o salvar mantém os gravados).
            handler.ConfiguracaoDasFolhas = raiz.TryGetProperty("configuracao", out var configuracao) && configuracao.ValueKind == JsonValueKind.Object
                ? configuracao.Deserialize<ConfiguracaoDasFolhas>(GerenciadorDeElevacoesHandler.JsonDaJanela)
                : null;
            handler.NomeNovo = raiz.TryGetProperty("nome", out var nome) && nome.ValueKind == JsonValueKind.String ? nome.GetString() : null;
            handler.Tela = raiz.TryGetProperty("tela", out var tela) && tela.ValueKind == JsonValueKind.String ? tela.GetString() : null;
            handler.RegrasDeDetalhe = raiz.TryGetProperty("regras", out var regras) && regras.ValueKind == JsonValueKind.Array
                ? regras.EnumerateArray().Select(item => item.GetString() ?? string.Empty).ToList()
                : null;

            evento.Raise();
        }
    }
}
