using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Core.Elevacoes;
using JFSForge.Revit.Application;
using JFSForge.Revit.Services;
using JFSForge.Revit.Services.Elevacoes;
using JFSForge.UI.Windows;

namespace JFSForge.Revit.ExternalEventHandlers
{
    /// <summary>
    /// Ações da janela "Gerenciador de Elevações" (thread do Revit). Cada mensagem da janela vira uma operação de
    /// <see cref="OperacoesDeElevacoes"/> (as mesmas dos atalhos do ribbon); aqui só ficam a conversa com a janela —
    /// resultados, a pergunta sobre anexar paredes que já têm elevação e o estado, que sempre volta no fim.
    /// Anexar parede que já tem elevação espera a janela confirmar (a mesma pergunta do atalho do ribbon).
    /// </summary>
    internal class GerenciadorDeElevacoesHandler : IHandlerDeJanela
    {
        public string Acao { get; set; } = "carregar";
        public string? Conjunto { get; set; }
        public List<string> Conjuntos { get; set; } = new();
        public long Parede { get; set; }
        /// <summary>Elevação sem vínculo pedida (abrir ou vincular uma parede a ela).</summary>
        public long Elevacao { get; set; }
        /// <summary>Elevações a apagar (vazio = nenhuma).</summary>
        public List<long> Elevacoes { get; set; } = new();
        public bool CriarElevacao { get; set; }
        public MargensDoCrop? Margens { get; set; }
        public Dictionary<string, string>? Prefixos { get; set; }
        public List<CategoriaDeParede>? Categorias { get; set; }
        public ReactWindow? Janela { get; set; }

        /// <summary>Operação que espera a resposta da pergunta.</summary>
        private OperacaoDeConjunto? _pendente;

        public void Execute(UIApplication app)
        {
            var uidoc = app.ActiveUIDocument;
            if (uidoc?.Document is not { } doc)
            {
                Enviar(new { tipo = "erro", mensagem = "Abra um projeto para gerenciar as elevações." });
                return;
            }

            try
            {
                var resultado = Fazer(uidoc, doc);
                if (resultado != null)
                    Enviar(new { tipo = "resultado", tom = resultado.Tom, titulo = resultado.Titulo, detalhes = resultado.Detalhes });
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                // Esc numa seleção: só volta ao estado.
            }
            catch (Exception e)
            {
                Enviar(new { tipo = "resultado", tom = "erro", titulo = "Não foi possível concluir", detalhes = new[] { e.Message } });
            }

            EnviarEstado(uidoc);
            if (Acao != "carregar")
                Janela?.Dispatcher.Invoke(() => Janela.TrazerParaFrente());
        }

        public string GetName() => "Gerenciador de Elevações";

        /// <summary>Faz a ação pedida; devolve o resultado a mostrar (null = nada a dizer).</summary>
        private ResultadoDeElevacoes? Fazer(UIDocument uidoc, Document doc)
        {
            switch (Acao)
            {
                case "criarTodas": return OperacoesDeElevacoes.CriarTodas(doc, uidoc.ActiveView);
                case "limpar": return OperacoesDeElevacoes.Limpar(doc);
                case "renumerar": return OperacoesDeElevacoes.Renumerar(doc);
                case "vincular": return OperacoesDeElevacoes.Vincular(doc);
                case "ajustarCrop": return OperacoesDeElevacoes.AjustarCrops(doc, Conjuntos);
                case "ajustarSelecionadas": return OperacoesDeElevacoes.AjustarElevacoes(doc, SelecaoDeElevacoes.ElevacoesEscolhidas(uidoc));
                case "ocultarCrop": return OperacoesDeElevacoes.OcultarCrops(doc);
                case "criarElevacao": return OperacoesDeElevacoes.CriarElevacoesDosConjuntos(doc, uidoc.ActiveView, Conjuntos);
                case "novoConjunto": return NovoConjunto(uidoc);
                case "adicionarParedes": return AdicionarParedes(uidoc);
                case "vincularParede": return VincularParede(uidoc);
                case "apagarElevacoes": return OperacoesDeElevacoes.ApagarElevacoes(doc, Elevacoes);
                case "apagarSemVinculo": return OperacoesDeElevacoes.ApagarElevacoesSemVinculo(doc);
                case "abrirElevacao":
                    uidoc.RequestViewChange(ElevacaoPedida(doc));
                    return null;
                case "responder": return Responder(uidoc);
                case "cancelarPergunta":
                    _pendente = null;
                    return null;
                case "vincularElevacao":
                    var marcador = SelecaoDeElevacoes.EscolherMarcador(uidoc, "Selecione o marcador da elevação que representa este conjunto");
                    return OperacoesDeElevacoes.VincularElevacao(doc, ConjuntoPedido, marcador);
                case "removerParede":
                    OperacoesDeElevacoes.RemoverParede(doc, ConjuntoPedido, Parede);
                    return null;
                case "remover":
                    OperacoesDeElevacoes.DesfazerConjunto(doc, ConjuntoPedido);
                    return null;
                case "mostrar":
                    Mostrar(uidoc);
                    return null;
                case "abrir":
                    Abrir(uidoc);
                    return null;
                case "salvarMargens":
                    Gravar(doc, "Elevações · margens do crop", dados => dados.Margens = Margens ?? dados.Margens);
                    return null;
                case "salvarPrefixos":
                    Gravar(doc, "Elevações · prefixos", GravarPrefixos);
                    return null;
                case "salvarCategorias":
                    return GravarCategorias(doc);
                default: // carregar
                    return null;
            }
        }

        // ===== Conjuntos (podem perguntar) =====

        private ResultadoDeElevacoes? NovoConjunto(UIDocument uidoc)
        {
            var referencia = SelecaoDeElevacoes.EscolherParede(uidoc, "Selecione a parede de referência (o marcador fica do lado de dentro dela)");
            var conexoes = SelecaoDeElevacoes.EscolherConexoes(uidoc, referencia, Array.Empty<long>());
            return PerguntarOuExecutar(uidoc, OperacaoDeConjunto.Novo(referencia.Id.Value, conexoes, CriarElevacao));
        }

        private ResultadoDeElevacoes? AdicionarParedes(UIDocument uidoc)
        {
            var doc = uidoc.Document;
            var conjunto = RepositorioDeElevacoes.Carregar(doc).Conjunto(ConjuntoPedido)
                ?? throw new InvalidOperationException("O conjunto não existe mais (a lista foi atualizada).");
            if (doc.GetElement(new ElementId(conjunto.ParedeDeReferencia)) is not Wall referencia)
                throw new InvalidOperationException("A parede de referência do conjunto foi excluída.");

            var novas = SelecaoDeElevacoes.EscolherConexoes(uidoc, referencia, conjunto.Paredes);
            return novas.Count == 0 ? null : PerguntarOuExecutar(uidoc, OperacaoDeConjunto.Adicionar(conjunto.Id, novas));
        }

        /// <summary>
        /// Elevação sem vínculo da lista: escolher no Revit a parede dela (dá para escolher com a elevação aberta). A parede
        /// vira a referência de um conjunto novo com esta elevação; se ela já tem outra, a pergunta de anexar decide.
        /// </summary>
        private ResultadoDeElevacoes? VincularParede(UIDocument uidoc)
        {
            var vista = ElevacaoPedida(uidoc.Document);
            var parede = SelecaoDeElevacoes.EscolherParede(uidoc, $"Selecione a parede da elevação {vista.Name}");
            return PerguntarOuExecutar(uidoc, OperacoesDeElevacoes.ParaVincularParede(uidoc.Document, parede.Id.Value, vista.Id.Value));
        }

        private ViewSection ElevacaoPedida(Document doc) =>
            ServicoDeElevacoes.ElevacaoSemParede(doc, RepositorioDeElevacoes.Carregar(doc), Elevacao)
            ?? throw new InvalidOperationException("A elevação não existe mais ou já mostra uma parede (a lista foi atualizada).");

        private ResultadoDeElevacoes? PerguntarOuExecutar(UIDocument uidoc, OperacaoDeConjunto operacao)
        {
            var plano = OperacoesDeElevacoes.PlanejarAnexo(uidoc.Document, operacao);
            if (!plano.Pergunta)
                return OperacoesDeElevacoes.Anexar(uidoc.Document, uidoc.ActiveView, operacao);

            _pendente = operacao;
            Enviar(new
            {
                tipo = "pergunta",
                titulo = plano.Titulo,
                linhas = plano.Linhas,
                rotuloDeConfirmar = plano.RotuloDeConfirmar,
            });
            return null;
        }

        /// <summary>Confirmou a pergunta: anexa (o plano é refeito com o projeto de agora).</summary>
        private ResultadoDeElevacoes Responder(UIDocument uidoc)
        {
            if (_pendente is not { } pendente)
                return ResultadoDeElevacoes.Aviso("A pergunta expirou", new[] { "Faça a operação de novo." });

            _pendente = null;
            return OperacoesDeElevacoes.Anexar(uidoc.Document, uidoc.ActiveView, pendente);
        }

        // ===== Navegar =====

        private void Mostrar(UIDocument uidoc)
        {
            var conjunto = RepositorioDeElevacoes.Carregar(uidoc.Document).Conjunto(ConjuntoPedido);
            var ids = conjunto == null ? new List<ElementId>() : ServicoDeElevacoes.Paredes(uidoc.Document, conjunto).Select(parede => parede.Id).ToList();
            if (ids.Count == 0)
                return;

            uidoc.Selection.SetElementIds(ids);
            uidoc.ShowElements(ids);
        }

        private void Abrir(UIDocument uidoc)
        {
            if (RepositorioDeElevacoes.Carregar(uidoc.Document).Conjunto(ConjuntoPedido) is { } conjunto
                && ServicoDeElevacoes.Vista(uidoc.Document, conjunto) is { } vista)
                uidoc.RequestViewChange(vista);
        }

        // ===== Gravar escolhas =====

        private static void Gravar(Document doc, string nome, Action<DadosDasElevacoes> mudar)
        {
            var dados = RepositorioDeElevacoes.Carregar(doc);
            mudar(dados);
            RepositorioDeElevacoes.Salvar(doc, dados, nome);
        }

        /// <summary>Grava os prefixos por tipo; um prefixo vazio ou igual ao de fábrica não é guardado (segue a fábrica).</summary>
        private void GravarPrefixos(DadosDasElevacoes dados)
        {
            foreach (var (tipo, prefixo) in Prefixos ?? new Dictionary<string, string>())
            {
                var limpo = prefixo.Trim();
                if (limpo.Length == 0 || limpo == PrefixosPorTipo.DeFabrica(tipo))
                    dados.Prefixos.Remove(tipo);
                else
                    dados.Prefixos[tipo] = limpo;
            }
        }

        /// <summary>Grava a lista de categorias, se ela é válida (nomes e comentários preenchidos e sem repetir).</summary>
        private ResultadoDeElevacoes? GravarCategorias(Document doc)
        {
            var categorias = (Categorias ?? new List<CategoriaDeParede>())
                .Select(categoria => new CategoriaDeParede
                {
                    Id = string.IsNullOrWhiteSpace(categoria.Id) ? Guid.NewGuid().ToString("N") : categoria.Id,
                    Nome = categoria.Nome.Trim(),
                    Comentario = categoria.Comentario.Trim(),
                    Incluir = categoria.Incluir,
                })
                .ToList();
            if (CategoriasDeParede.Problema(categorias) is { } problema)
                return ResultadoDeElevacoes.Erro("Categorias não salvas", new[] { problema });

            Gravar(doc, "Elevações · categorias de parede", dados => dados.Categorias = categorias);
            return null;
        }

        // ===== Estado =====

        private string ConjuntoPedido => Conjunto ?? throw new InvalidOperationException("Nenhum conjunto pedido.");

        private void EnviarEstado(UIDocument uidoc)
        {
            var doc = uidoc.Document;
            var dados = RepositorioDeElevacoes.Carregar(doc);

            var conjuntos = dados.Conjuntos.Select(conjunto =>
            {
                var vista = ServicoDeElevacoes.Vista(doc, conjunto);
                return new
                {
                    id = conjunto.Id,
                    elevacao = vista == null ? null : new { id = vista.Id.Value, nome = vista.Name },
                    situacao = ServicoDeElevacoes.Situacao(doc, conjunto) switch
                    {
                        SituacaoDoConjunto.Ok => "ok",
                        SituacaoDoConjunto.SemElevacao => "semElevacao",
                        SituacaoDoConjunto.ElevacaoExcluida => "elevacaoExcluida",
                        SituacaoDoConjunto.ParedeExcluida => "paredeExcluida",
                        _ => "referenciaExcluida",
                    },
                    paredes = conjunto.Paredes.Select(id => DescreverParede(doc, id, id == conjunto.ParedeDeReferencia)).ToList(),
                    // Fora das categorias incluídas: a referência existe e a categoria dela não entra (excluída continua na lista principal).
                    incluido = doc.GetElement(new ElementId(conjunto.ParedeDeReferencia)) is not Wall referencia
                        || GestaoDeElevacoes.Incluida(dados, referencia),
                };
            }).ToList();

            var numeradas = GestaoDeElevacoes.ElevacoesNumeradas(doc, dados);
            var numeracao = numeradas
                .GroupBy(item => item.Prefixo)
                .OrderBy(grupo => grupo.Key, StringComparer.Ordinal)
                .Select(grupo => new
                {
                    prefixo = grupo.Key,
                    quantidade = grupo.Count(),
                    tipos = grupo.Select(item => item.Tipo).Distinct().OrderBy(tipo => tipo).ToList(),
                })
                .ToList();

            var semVinculo = GestaoDeElevacoes.SemVinculo(doc, dados);
            var bloqueios = GestaoDeElevacoes.Bloqueios(doc, dados, semVinculo);
            var contagem = GestaoDeElevacoes.ContarPorCategoria(doc, dados);
            Enviar(new
            {
                tipo = "estado",
                bloqueios = new { vincular = bloqueios.Vincular, criarTodas = bloqueios.CriarTodas, renumerar = bloqueios.Renumerar },
                margens = new { lateralCm = dados.Margens.LateralCm, superiorCm = dados.Margens.SuperiorCm, inferiorCm = dados.Margens.InferiorCm },
                categorias = dados.Categorias.Select(categoria => new
                {
                    id = categoria.Id,
                    nome = categoria.Nome,
                    comentario = categoria.Comentario,
                    incluir = categoria.Incluir,
                    padrao = categoria.Padrao,
                    paredes = contagem.PorCategoria.GetValueOrDefault(categoria.Id),
                }).ToList(),
                paredesSemCategoria = contagem.SemCategoria,
                tipos = GestaoDeElevacoes.Tipos(doc, dados).Select(tipo => new
                {
                    tipo = tipo.Tipo,
                    prefixo = tipo.Prefixo,
                    prefixoDeFabrica = PrefixosPorTipo.DeFabrica(tipo.Tipo),
                    paredes = tipo.Paredes,
                    comElevacao = tipo.ComElevacao,
                    categoria = tipo.Categoria,
                }).ToList(),
                elevacoesQueFaltam = GestaoDeElevacoes.ElevacoesQueFaltam(doc, dados),
                marcadoresVazios = GestaoDeElevacoes.MarcadoresVazios(doc).Count,
                vinculosQuebrados = GestaoDeElevacoes.VinculosQuebrados(doc, dados),
                elevacoesSemVinculo = semVinculo.Select(item => new
                {
                    id = item.Vista.Id.Value,
                    nome = item.Vista.Name,
                    // A parede que ela parece mostrar; vinculável: o passo Vincular a liga (a parede ainda não tem elevação).
                    sugerida = item.Parede is { } parede ? OperacoesDeElevacoes.Rotulo(doc, parede.Id.Value) : null,
                    vinculavel = item.Vinculavel,
                }).ToList(),
                numeracao,
                conjuntos,
            });
        }

        private static object DescreverParede(Document doc, long id, bool referencia)
        {
            if (doc.GetElement(new ElementId(id)) is not Wall parede)
                return new { id, rotulo = $"Parede {id}", detalhe = "excluída", existe = false, referencia };

            var comprimento = Unidades.EmCm((parede.Location as LocationCurve)?.Curve.Length ?? 0);
            return new
            {
                id,
                rotulo = OperacoesDeElevacoes.Rotulo(doc, id),
                detalhe = $"{parede.WallType.Name} · {comprimento:0} cm",
                existe = true,
                referencia,
            };
        }


        private void Enviar(object mensagem) => Janela?.EnviarMensagemParaReact(mensagem);
    }
}
