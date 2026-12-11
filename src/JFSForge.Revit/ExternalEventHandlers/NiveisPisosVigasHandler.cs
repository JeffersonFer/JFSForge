using System.Collections.Concurrent;
using System.Text.Json;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Core.Niveis;
using JFSForge.Revit.Application;
using JFSForge.Revit.Services.Niveis;
using JFSForge.UI.Windows;

namespace JFSForge.Revit.ExternalEventHandlers
{
    /// <summary>
    /// Ponte entre a janela "Níveis de pisos e vigas" (modeless) e o Revit: só troca mensagens; o trabalho fica nos
    /// serviços de <see cref="JFSForge.Revit.Services.Niveis"/>. Pedidos em fila, atendidos na thread do Revit.
    /// <para>Janela → Revit: pronto · atualizar{config} · salvarConfig{config} · aplicar{config, cotas, filtros, legenda} ·
    /// selecionar{cotaMm}.</para>
    /// <para>Revit → janela: estado · aplicado · erro.</para>
    /// </summary>
    internal class NiveisPisosVigasHandler : IHandlerDeJanela
    {
        private readonly ConcurrentQueue<JsonElement> _pedidos = new();

        /// <summary>Projeto em que a janela foi aberta.</summary>
        private Document? _documento;

        /// <summary>Configuração em uso (a da janela, mesmo antes de gravada) e os níveis lidos com ela.</summary>
        private ConfiguracaoDeNiveis _config = new();
        private IReadOnlyList<NivelAgrupado> _niveis = Array.Empty<NivelAgrupado>();

        public ReactWindow? Janela { get; set; }

        public void Preparar(string mensagemJson)
        {
            using var documento = JsonDocument.Parse(mensagemJson);
            _pedidos.Enqueue(documento.RootElement.Clone());
        }

        public void Execute(UIApplication app)
        {
            while (_pedidos.TryDequeue(out var pedido))
                Atender(app, pedido);
        }

        public string GetName() => "Níveis de pisos e vigas";

        private void Atender(UIApplication app, JsonElement pedido)
        {
            var tipo = pedido.TryGetProperty("tipo", out var valor) ? valor.GetString() : null;
            var uidoc = app.ActiveUIDocument;
            if (uidoc == null)
            {
                EnviarErro("Abra um projeto para usar os níveis de pisos e vigas.");
                return;
            }

            if (tipo == "pronto")
            {
                _documento = uidoc.Document;
                _config = RepositorioDeNiveis.Carregar(_documento).Configuracao;
            }

            if (_documento == null || !_documento.IsValidObject || !uidoc.Document.Equals(_documento))
            {
                EnviarErro($"Esta janela é do projeto \"{(_documento?.IsValidObject == true ? _documento.Title : "?")}\". Volte a ele para continuar.");
                return;
            }

            try
            {
                if (pedido.TryGetProperty("config", out var config))
                    _config = (config.Deserialize<ConfiguracaoDeNiveis>(RepositorioDeNiveis.Json) ?? new ConfiguracaoDeNiveis()).Normalizar();

                switch (tipo)
                {
                    case "pronto":
                    case "atualizar":
                        EnviarEstado(uidoc);
                        break;
                    case "salvarConfig":
                        SalvarConfig();
                        EnviarEstado(uidoc);
                        break;
                    case "aplicar":
                        Aplicar(uidoc, new OpcoesDeAplicacao(Marcado(pedido, "cotas"), Marcado(pedido, "filtros"), Marcado(pedido, "legenda")));
                        break;
                    case "selecionar":
                        Selecionar(uidoc, pedido.GetProperty("cotaMm").GetInt32());
                        break;
                }
            }
            catch (Exception erro)
            {
                EnviarErro(erro.Message);
            }
        }

        private static bool Marcado(JsonElement pedido, string nome) =>
            pedido.TryGetProperty(nome, out var valor) && valor.ValueKind == JsonValueKind.True;

        private void EnviarEstado(UIDocument uidoc)
        {
            var doc = _documento!;
            var gravados = RepositorioDeNiveis.Carregar(doc);
            _niveis = LeitorDeNiveis.Ler(doc, _config);
            var cores = PaletaDeNiveis.Resolver(_niveis, _config);
            var vista = uidoc.ActiveView;
            var legenda = VistaDaLegenda.Encontrar(doc, _config.Legenda, gravados.Legenda);
            var contagem = FiltrosDeNiveis.Contar(doc);

            Janela?.EnviarMensagemParaReact(new
            {
                tipo = "estado",
                projeto = doc.Title,
                vista = new { nome = vista?.Name ?? "", aceitaCotas = CotasDeNiveis.Aceita(vista) },
                legenda = new { nome = legenda.Nome, existe = legenda.Existe, problema = legenda.Problema },
                quantasVistas = new { plantas = contagem.Plantas, elevacoes = contagem.Elevacoes, cortes = contagem.Cortes, vistas3D = contagem.Vistas3D },
                tiposDeCota = Lista(CotasDeNiveis.Tipos(doc)),
                tiposDeTexto = Lista(EstilosDaLegenda.TiposDeTexto(doc)),
                linhasDaBorda = Lista(EstilosDaLegenda.LinhasDaBorda(doc)),
                linhaPadraoDaBorda = EstilosDaLegenda.LinhaPadrao(doc)?.Value,
                coresDeFabrica = PaletaDeNiveis.Preferenciais,
                config = JsonSerializer.SerializeToElement(_config, RepositorioDeNiveis.Json),
                configGravada = JsonSerializer.Serialize(gravados.Configuracao, RepositorioDeNiveis.Json) == JsonSerializer.Serialize(_config, RepositorioDeNiveis.Json),
                niveis = _niveis.Select(nivel => new
                {
                    cotaMm = nivel.CotaMm,
                    rotulo = nivel.Rotulo,
                    pisos = nivel.Quantos(CategoriaDoNivel.Piso),
                    vigas = nivel.Quantos(CategoriaDoNivel.Viga),
                    cor = cores.TryGetValue(nivel.CotaMm, out var cor) ? cor : null,
                }),
            });
        }

        private static IEnumerable<object> Lista(IEnumerable<(long Id, string Nome)> itens) =>
            itens.Select(item => new { id = item.Id, nome = item.Nome });

        private void SalvarConfig()
        {
            var doc = _documento!;
            using var transacao = new Transaction(doc, "Níveis de pisos e vigas · configurações");
            transacao.Start();
            var dados = RepositorioDeNiveis.Carregar(doc);
            dados.Configuracao = _config;
            RepositorioDeNiveis.Gravar(doc, dados);
            transacao.Commit();
        }

        private void Aplicar(UIDocument uidoc, OpcoesDeAplicacao opcoes)
        {
            var relatorio = AplicacaoDeNiveis.Aplicar(_documento!, uidoc.ActiveView, _config, opcoes);
            Janela?.EnviarMensagemParaReact(new { tipo = "aplicado", feito = relatorio.Feito, problemas = relatorio.Problemas });
            EnviarEstado(uidoc);

            // Só a legenda pede atenção numa outra vista; as cotas e os filtros já estão na vista ativa.
            if (relatorio.Legenda != null && !opcoes.Cotas && !opcoes.Filtros)
                uidoc.RequestViewChange(relatorio.Legenda);
        }

        private void Selecionar(UIDocument uidoc, int cotaMm)
        {
            var nivel = _niveis.FirstOrDefault(item => item.CotaMm == cotaMm);
            if (nivel == null)
                return;

            var ids = nivel.Elementos.Select(topo => new ElementId(topo.Id)).ToList();
            uidoc.Selection.SetElementIds(ids);
            try { uidoc.ShowElements(ids); } catch (Autodesk.Revit.Exceptions.ApplicationException) { /* fora da vista: fica só a seleção */ }
        }

        private void EnviarErro(string mensagem) => Janela?.EnviarMensagemParaReact(new { tipo = "erro", mensagem });
    }
}
