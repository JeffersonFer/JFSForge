using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Core.Elevacoes;
using JFSForge.Revit.Application;
using JFSForge.Revit.Services;
using JFSForge.Revit.Services.Elevacoes;
using JFSForge.UI.Windows;
using System.Text.Json;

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
        /// <summary>Elevação pedida: abrir, vincular uma parede, renomear ou mostrar o marcador.</summary>
        public long Elevacao { get; set; }
        /// <summary>Elevações pedidas: apagar, conferir, marcar ou desmarcar como detalhe.</summary>
        public List<long> Elevacoes { get; set; } = new();
        public bool CriarElevacao { get; set; }
        public MargensDoCrop? Margens { get; set; }
        public Dictionary<string, string>? Prefixos { get; set; }
        public List<CategoriaDeParede>? Categorias { get; set; }
        public List<string>? RegrasDeDetalhe { get; set; }
        /// <summary>Novo nome da <see cref="Elevacao"/> (renomear).</summary>
        /// <summary>Como a janela escreve e lê os objetos (camelCase).</summary>
        public static readonly JsonSerializerOptions JsonDaJanela = new(JsonSerializerDefaults.Web);

        public string? NomeNovo { get; set; }
        /// <summary>A tela cujos padrões restaurar ("numeracao", "crop", "folhas", "categorias", "detalhes").</summary>
        public string? Tela { get; set; }
        /// <summary>Folha pedida (escolher a folha inicial).</summary>
        public long Folha { get; set; }
        /// <summary>Tipo de carimbo pedido (incluir ou excluir dos formatos das folhas).</summary>
        public long Formato { get; set; }
        public ConfiguracaoDasFolhas? ConfiguracaoDasFolhas { get; set; }
        public ReactWindow? Janela { get; set; }

        /// <summary>O que fazer se a janela confirmar a pergunta (anexar paredes, organizar folhas).</summary>
        private Func<UIDocument, ResultadoDeElevacoes>? _pendente;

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
                // Renomeada ou com regra nova, a elevação de um conjunto que virou detalhe pelo nome sai dele antes de tudo.
                var soltas = OperacoesDeDetalhes.SoltarDetalhesPeloNome(doc);
                var resultado = Fazer(uidoc, doc);
                if (resultado == null && soltas.Count > 0)
                    resultado = ResultadoDeElevacoes.Aviso("Elevações viraram detalhe pelo nome",
                        new[] { $"{OperacoesDeElevacoes.Resumir(soltas)} saíram dos conjuntos: o nome tem um texto das regras de detalhe. Renomeie para voltar a ser de parede." });
                // Pinta (ou deixa de pintar) os marcadores das elevações de detalhe: depois da ação, que pode ter mudado nomes.
                if (OperacoesDeDetalhes.SincronizarFiltro(doc) is { } problemaDoFiltro && resultado == null)
                    resultado = ResultadoDeElevacoes.Aviso("Filtro de detalhes", new[] { problemaDoFiltro });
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
                case "renumerarLegado": return OperacoesDeElevacoes.RenumerarLegado(doc);
                case "vincular": return OperacoesDeElevacoes.Vincular(doc);
                case "ajustarCrop": return OperacoesDeElevacoes.AjustarCrops(doc, Conjuntos);
                case "ajustarTodas": return OperacoesDeElevacoes.AjustarTodas(doc);
                case "alternarCrop": return OperacoesDeElevacoes.AlternarCrops(doc);
                case "criarElevacao": return OperacoesDeElevacoes.CriarElevacoesDosConjuntos(doc, uidoc.ActiveView, Conjuntos);
                case "novoConjunto": return NovoConjunto(uidoc);
                case "adicionarParedes": return AdicionarParedes(uidoc);
                case "vincularParede": return VincularParede(uidoc);
                case "apagarElevacoes": return OperacoesDeElevacoes.ApagarElevacoes(doc, Elevacoes);
                case "apagarSemVinculo": return OperacoesDeElevacoes.ApagarElevacoesSemVinculo(doc);
                case "conferirElevacoes": return OperacoesDeDetalhes.ConferirElevacoes(doc, Elevacoes);
                case "conferirComoDetalhe": return OperacoesDeDetalhes.ConferirComoDetalhe(doc, Elevacoes);
                case "marcarDetalhe": return OperacoesDeDetalhes.MarcarComoDetalhe(doc, Elevacoes, detalhe: true);
                case "desmarcarDetalhe": return OperacoesDeDetalhes.MarcarComoDetalhe(doc, Elevacoes, detalhe: false);
                case "renomearElevacao": return OperacoesDeDetalhes.RenomearElevacao(doc, Elevacao, NomeNovo ?? string.Empty);
                case "salvarRegrasDeDetalhe": return OperacoesDeDetalhes.SalvarRegras(doc, RegrasDeDetalhe ?? new List<string>());
                case "escolherFolhaInicial": return OperacoesDeFolhas.EscolherFolhaInicial(doc, Folha);
                case "salvarConfiguracaoDasFolhas":
                    return OperacoesDeFolhas.SalvarConfiguracao(doc, ConfiguracaoDasFolhas ?? new ConfiguracaoDasFolhas());
                case "organizarFolhas": return OrganizarFolhas(uidoc);
                case "incluirFormatoDeFolha": return OperacoesDeFolhas.IncluirFormato(doc, Formato);
                case "excluirFormatoDeFolha": return OperacoesDeFolhas.ExcluirFormato(doc, Formato);
                case "abrirElevacao":
                    uidoc.RequestViewChange(ElevacaoPedida(doc));
                    return null;
                case "responder": return Responder(uidoc);
                case "cancelarPergunta":
                    _pendente = null;
                    return null;
                case "criarElevacaoDaParede":
                    return PerguntarOuExecutar(uidoc, OperacaoDeConjunto.Novo(ParedeLivre(doc).Id.Value, new List<long>(), criarElevacao: true));
                case "vincularElevacaoAParede":
                    return VincularElevacaoAParede(uidoc);
                case "mostrarParede":
                    Selecionar(uidoc, new[] { ParedeLivre(doc).Id });
                    return null;
                case "mostrarElevacao": return MostrarElevacao(uidoc);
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
                case "salvarPrefixos": return SalvarPrefixos(doc);
                case "restaurarPadroes": return RestaurarPadroes(doc);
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

        /// <summary>A parede pedida pela janela (ainda sem conjunto).</summary>
        private Wall ParedeLivre(Document doc) =>
            doc.GetElement(new ElementId(Parede)) as Wall
            ?? throw new InvalidOperationException("A parede não existe mais (a lista foi atualizada).");

        /// <summary>Parede sem elevação: escolhe no Revit o marcador de uma elevação sem parede e liga os dois.</summary>
        private ResultadoDeElevacoes? VincularElevacaoAParede(UIDocument uidoc)
        {
            var doc = uidoc.Document;
            var parede = ParedeLivre(doc);
            var marcador = SelecaoDeElevacoes.EscolherMarcador(uidoc, $"Selecione o marcador da elevação de {OperacoesDeElevacoes.Rotulo(doc, parede.Id.Value)}");
            var vistas = ServicoDeElevacoes.VistasDoMarcador(doc, marcador).ToList();
            if (vistas.Count != 1)
                return ResultadoDeElevacoes.Aviso("Marcador com mais de uma elevação", new[] { "Selecione um marcador com uma elevação só." });
            if (ServicoDeElevacoes.ElevacaoSemParede(doc, RepositorioDeElevacoes.Carregar(doc), vistas[0].Id.Value) == null)
                return ResultadoDeElevacoes.Aviso("Essa elevação já tem parede", new[] { $"{vistas[0].Name} é a elevação de outro conjunto: escolha uma elevação sem vínculo." });
            return PerguntarOuExecutar(uidoc, OperacoesDeElevacoes.ParaVincularParede(doc, parede.Id.Value, vistas[0].Id.Value));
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

            _pendente = documento => OperacoesDeElevacoes.Anexar(documento.Document, documento.ActiveView, operacao);
            Enviar(new
            {
                tipo = "pergunta",
                titulo = plano.Titulo,
                linhas = plano.Linhas,
                rotuloDeConfirmar = plano.RotuloDeConfirmar,
            });
            return null;
        }

        /// <summary>Organizar folhas: mostra a prévia (o que cada folha recebe, as criadas e apagadas) e espera a confirmação.</summary>
        private ResultadoDeElevacoes? OrganizarFolhas(UIDocument uidoc)
        {
            var (plano, bloqueio) = OperacoesDeFolhas.Previa(uidoc);
            if (plano == null)
                return ResultadoDeElevacoes.Aviso("Folhas não organizadas", new[] { bloqueio! });

            _pendente = OperacoesDeFolhas.Organizar;
            var novas = plano.Folhas.Count(folha => folha.Nova);
            Enviar(new
            {
                tipo = "pergunta",
                titulo = $"Organizar {plano.Folhas.Count} folha(s) de elevações"
                    + (novas > 0 ? $" ({novas} nova(s))" : "") + (plano.Apagadas.Count > 0 ? $", apagar {plano.Apagadas.Count}" : ""),
                linhas = OperacoesDeFolhas.LinhasDaPergunta(plano),
                rotuloDeConfirmar = "Organizar folhas",
            });
            return null;
        }

        /// <summary>Confirmou a pergunta: faz a operação (refeita com o projeto de agora).</summary>
        private ResultadoDeElevacoes Responder(UIDocument uidoc)
        {
            if (_pendente is not { } pendente)
                return ResultadoDeElevacoes.Aviso("A pergunta expirou", new[] { "Faça a operação de novo." });

            _pendente = null;
            return pendente(uidoc);
        }

        // ===== Navegar =====

        private void Mostrar(UIDocument uidoc)
        {
            var conjunto = RepositorioDeElevacoes.Carregar(uidoc.Document).Conjunto(ConjuntoPedido);
            if (conjunto != null)
                Selecionar(uidoc, ServicoDeElevacoes.Paredes(uidoc.Document, conjunto).Select(parede => parede.Id).ToList());
        }

        /// <summary>Seleciona e mostra o marcador da elevação pedida (qualquer uma: de parede, sem vínculo ou de detalhe).</summary>
        private ResultadoDeElevacoes? MostrarElevacao(UIDocument uidoc)
        {
            if (uidoc.Document.GetElement(new ElementId(Elevacao)) is ViewSection vista && ServicoDeElevacoes.MarcadorDe(uidoc.Document, vista) is { } marcador)
            {
                Selecionar(uidoc, new[] { marcador.Id });
                return null;
            }
            return ResultadoDeElevacoes.Aviso("Marcador não encontrado", new[] { "A elevação não tem marcador numa planta." });
        }

        private static void Selecionar(UIDocument uidoc, ICollection<ElementId> ids)
        {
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

        /// <summary>Grava os prefixos, se nenhuma regra de detalhe pega os nomes que eles dariam (as elevações virariam detalhe).</summary>
        private ResultadoDeElevacoes? SalvarPrefixos(Document doc)
        {
            var dados = RepositorioDeElevacoes.Carregar(doc);
            GravarPrefixos(dados);
            if (RegrasDeDetalhePeloNome.Problema(dados.RegrasDeDetalhe, OperacoesDeDetalhes.PrefixosEmUso(doc, dados)) is { } problema)
                return ResultadoDeElevacoes.Erro("Prefixos não salvos", new[] { problema });
            RepositorioDeElevacoes.Salvar(doc, dados, "Elevações · prefixos");
            return null;
        }

        /// <summary>
        /// Volta as configurações de uma tela às de fábrica. As regras de detalhe passam pelo salvar delas (soltam dos
        /// conjuntos o que virar detalhe); prefixos e categorias não podem deixar uma regra pegar nomes de parede.
        /// </summary>
        private ResultadoDeElevacoes RestaurarPadroes(Document doc)
        {
            var (tela, nome) = Tela switch
            {
                "numeracao" => (TelaComPadroes.Numeracao, "Tipos e numeração"),
                "crop" => (TelaComPadroes.Crop, "Crop"),
                "folhas" => (TelaComPadroes.Folhas, "Folhas"),
                "categorias" => (TelaComPadroes.Categorias, "Categorias de parede"),
                "detalhes" => (TelaComPadroes.Detalhes, "Elevações de detalhe"),
                _ => throw new InvalidOperationException($"Tela desconhecida: {Tela}."),
            };
            if (tela == TelaComPadroes.Detalhes)
            {
                var resultado = OperacoesDeDetalhes.SalvarRegras(doc, RegrasDeDetalhePeloNome.DeFabrica());
                return resultado.Tom == "sucesso" ? ResultadoDeElevacoes.Sucesso($"Padrões de {nome} restaurados") : resultado;
            }

            var dados = RepositorioDeElevacoes.Carregar(doc);
            dados.RestaurarPadroes(tela);
            if (RegrasDeDetalhePeloNome.Problema(dados.RegrasDeDetalhe, OperacoesDeDetalhes.PrefixosEmUso(doc, dados)) is { } problema)
                return ResultadoDeElevacoes.Erro($"Padrões de {nome} não restaurados", new[] { problema });
            RepositorioDeElevacoes.Salvar(doc, dados, $"Elevações · restaurar padrões ({nome})");
            return ResultadoDeElevacoes.Sucesso($"Padrões de {nome} restaurados");
        }

        /// <summary>Muda os prefixos por tipo; um prefixo vazio ou igual ao de fábrica não é guardado (segue a fábrica).</summary>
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
                var afastamento = vista != null && doc.GetElement(new ElementId(conjunto.ParedeDeReferencia)) is Wall daReferencia
                    ? ServicoDeElevacoes.AfastamentoDaFace(vista, daReferencia)
                    : null;
                return new
                {
                    id = conjunto.Id,
                    elevacao = vista == null ? null : new { id = vista.Id.Value, nome = vista.Name },
                    // Do plano da elevação à face da referência (cm); suspeito: além de 0,30 (o plugin cria a 0,25).
                    afastamentoCm = afastamento is { } cm ? Math.Round(cm, 2) : (double?)null,
                    afastamentoSuspeito = afastamento is { } valor && InferenciaDeParede.AfastamentoSuspeito(valor),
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
            var filtro = FiltroDeDetalhes.Estado(doc);
            var folhas = FolhasDeElevacoes.Situacao(doc, dados, OperacoesDeFolhas.BloqueioDasEtapas(bloqueios.Renumerar));
            Enviar(new
            {
                tipo = "estado",
                bloqueios = new { conferir = EtapasDasElevacoes.BloqueioDeConferir(GestaoDeElevacoes.Pendencias(doc, dados, semVinculo)), vincular = bloqueios.Vincular, criarTodas = bloqueios.CriarTodas, renumerar = bloqueios.Renumerar },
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
                    // Nova: o usuário ainda não disse se é de detalhe (as etapas travam até conferir).
                    nova = dados.PrecisaConferir(item.Vista.Id.Value),
                }).ToList(),
                // Paredes das categorias incluídas fora de qualquer conjunto: Criar todas faria a elevação delas.
                paredesSemElevacao = GestaoDeElevacoes.ParedesSemConjunto(doc, dados)
                    .Select(parede => DescreverParede(doc, parede.Id.Value, referencia: true)).ToList(),
                // Fora das etapas e das folhas: pelo nome (regras) ou marcadas pelo usuário.
                elevacoesDeDetalhe = ServicoDeElevacoes.ElevacoesDeDetalhe(doc, dados)
                    .Select(item => new
                    {
                        id = item.Vista.Id.Value,
                        nome = item.Vista.Name,
                        // O texto da regra que o nome contém; null = só marcada com "É detalhe" (nome fora das regras).
                        regra = item.Regra,
                        nova = dados.PrecisaConferir(item.Vista.Id.Value),
                    }).ToList(),
                regrasDeDetalhe = dados.RegrasDeDetalhe,
                filtroDeDetalhes = new { ativo = filtro.Ativo, vistas = filtro.Vistas, problema = filtro.Problema },
                folhas = DescreverFolhas(folhas, dados.Folhas),
                numeracao,
                conjuntos,
            });
        }

        private static object DescreverFolhas(SituacaoDasFolhas situacao, ConfiguracaoDasFolhas configuracao) => new
        {
            inicial = situacao.Inicial?.Id.Value,
            opcoes = situacao.Todas.Select(folha => new { id = folha.Id.Value, rotulo = FolhasDeElevacoes.Rotulo(folha) }).ToList(),
            detectadas = situacao.Detectadas.Select(detectada => new
            {
                id = detectada.Folha.Id.Value,
                rotulo = FolhasDeElevacoes.Rotulo(detectada.Folha),
                elevacoes = detectada.Elevacoes.Select(vista => vista.Name).OrderBy(nome => nome, OrdemNatural.Comparador).ToList(),
                outras = detectada.Outras,
            }).ToList(),
            foraDeFolha = situacao.ForaDeFolha.Select(vista => vista.Name).ToList(),
            // Os incluídos, do maior ao menor (o maior enche as folhas); existe = o tipo de carimbo ainda está no projeto.
            formatos = situacao.Formatos.OrderByDescending(formato => formato.Formato.Area).Select(formato => new
            {
                id = formato.Formato.Id,
                nome = formato.Tipo is { } tipo ? FolhasDeElevacoes.NomeDoFormato(tipo) : $"Carimbo apagado ({formato.Formato.Id})",
                larguraCm = formato.Formato.LarguraCm,
                alturaCm = formato.Formato.AlturaCm,
                existe = formato.Tipo != null,
            }).ToList(),
            carimbos = situacao.Carimbos.Select(tipo => new { id = tipo.Id.Value, nome = FolhasDeElevacoes.NomeDoFormato(tipo) }).ToList(),
            titulos = situacao.Titulos.Select(tipo => new { id = tipo.Id.Value, nome = VistasNaFolha.NomeDoTipo(tipo) }).ToList(),
            configuracao = JsonSerializer.SerializeToElement(configuracao, JsonDaJanela),
            bloqueio = situacao.Bloqueio,
        };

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
