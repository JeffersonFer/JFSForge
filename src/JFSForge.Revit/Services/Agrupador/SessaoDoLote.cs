using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Core.Fluxo;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Revit.Commands;
using JFSForge.Revit.Services.Elevacoes;
using JFSForge.Revit.Services.Fluxo;
using JFSForge.Revit.Services.PrimeiraFiada;
using JFSForge.UI.Windows.Colmeia;

namespace JFSForge.Revit.Services.Agrupador
{
    /// <summary>
    /// Fluxo por lote na colmeia (docs/fluxo-por-lote.md, 11/12). O lote nasce num lançamento de fiadas com replicação na
    /// hora e guarda as paredes lançadas (um representante por grupo, com as cópias, e as paredes sem grupo). A colmeia do
    /// lote tem os botões Editar 1ª, Completar, Compatibilizar, Armar e Fiadas: cada etapa roda nos representantes e
    /// replica na hora. Um lote de cada vez; não é salvo; acaba ao armar tudo ou ao fechar a colmeia (com confirmação).
    /// </summary>
    internal sealed class SessaoDoLote
    {
        public static SessaoDoLote? Ativa { get; private set; }

        private const string Titulo = "Lote";
        private const string IdEditar = "editar", IdCompletar = "completar", IdCompatibilizar = "compatibilizar", IdArmar = "armar", IdFiadas = "fiadas";

        private readonly UIApplication _aplicacao;
        private readonly Document _documento;
        private readonly List<LancamentoAutomatico.Unidade> _itens;
        private readonly JanelaDaColmeia _janela;
        private readonly AcoesDoLote _acoes = new();
        private readonly ExternalEvent _evento;
        private ElementId? _vistaDaEdicao;
        private readonly Dictionary<string, ElementId> _elevacaoDaCelula = new();
        private IndicadorDaColmeia? _indicador;

        private SessaoDoLote(UIApplication aplicacao, List<LancamentoAutomatico.Unidade> itens)
        {
            _aplicacao = aplicacao;
            _documento = aplicacao.ActiveUIDocument.Document;
            _itens = itens;
            _acoes.Sessao = this;
            _evento = ExternalEvent.Create(_acoes);
            _janela = new JanelaDaColmeia(aplicacao.MainWindowHandle) { PermiteDesfazer = false };
            _janela.ModoLote(new[]
            {
                (IdEditar, "✎", "Editar 1ª", "Editar a 1ª fiada à mão: esconde o que não é do lote; clique de novo para concluir (replica e recria a 2ª)", DominioDaEdicao.Fiadas),
                (IdCompletar, "▤", "Completar", "Completar as fiadas do lote (abre as configurações uma vez) e replicar", DominioDaEdicao.Completar),
                (IdCompatibilizar, "◫", "Compatib.", "Compatibilizar os blocos do lote e replicar", DominioDaEdicao.Compatibilizar),
                (IdArmar, "≡", "Armar", "Abrir o armador só com as paredes do lote; ao processar, replica", DominioDaEdicao.Armar),
                (IdFiadas, "↻", "1ª + 2ª", "Lançar de novo a 1ª e a 2ª do lote inteiro, na mesma ordem, e replicar", DominioDaEdicao.Fiadas),
            });
            _janela.EtapaPedida += id => { _acoes.Pendentes.Enqueue(id); _evento.Raise(); Indicar(ModoDoIndicador.Ocupado); };
            _janela.Saiu += () => { _acoes.Pendentes.Enqueue("sair"); _evento.Raise(); };
            // Duplo clique num hexágono: abre a elevação da parede (como no editor de grupos).
            _janela.AbrirPedido += celula => { _acoes.Pendentes.Enqueue("abrir:" + celula.Id); _evento.Raise(); };
        }

        /// <summary>Representantes e paredes sem grupo do lote (as que as etapas processam).</summary>
        public IReadOnlyList<Wall> Representantes => _itens.Select(item => item.Parede).ToList();

        /// <summary>Todas as paredes do lote: representantes e cópias.</summary>
        public IEnumerable<Wall> Todas => _itens.SelectMany(item => new[] { item.Parede }.Concat(Copias(item)));

        public bool EhRepresentante(ElementId id) => _itens.Any(item => item.Parede.Id == id);

        /// <summary>
        /// Cria o lote (no fim de um lançamento com replicação na hora) e abre a colmeia dele. Devolve um aviso se não criou.
        /// </summary>
        public static string? Iniciar(UIApplication aplicacao, IEnumerable<LancamentoAutomatico.Unidade> itens)
        {
            var lista = itens.ToList();
            if (lista.Count == 0)
                return null;
            if (SessaoDeEdicao.Ativa != null)
                return "O editor de grupos está aberto: o lote não foi criado (feche o editor para trabalhar por lote).";

            Ativa?.Encerrar();
            var sessao = new SessaoDoLote(aplicacao, lista);
            Ativa = sessao;
            aplicacao.Application.DocumentClosing += sessao.AoFecharDocumento;
            sessao.AtualizarColmeia();
            sessao._janela.Show();
            return null;
        }

        private List<Wall> Copias(LancamentoAutomatico.Unidade item) =>
            LancamentoAutomatico.Copias(item)
                .Select(copia => _documento.GetElement(new ElementId(long.Parse(copia.CopiaId))) as Wall)
                .OfType<Wall>().ToList();

        // ── Etapas ──

        internal void Executar(UIApplication app, string pedido)
        {
            _indicador?.Esconder();
            if (!_documento.IsValidObject)
            {
                Encerrar();
                return;
            }
            if (pedido.StartsWith("abrir:"))
            {
                if (_elevacaoDaCelula.TryGetValue(pedido.Substring("abrir:".Length), out var vista)
                    && app.ActiveUIDocument?.Document.Equals(_documento) == true && _documento.GetElement(vista) is View elevacao)
                    app.ActiveUIDocument.RequestViewChange(elevacao);
                return;
            }
            if (_vistaDaEdicao != null && pedido != IdEditar && pedido != "sair")
            {
                _janela.Avisar("Edição da 1ª em andamento", "Conclua a edição (botão Editar 1ª) antes de rodar outra etapa.");
                return;
            }

            var configuracao = RepositorioDeConfiguracao.Carregar(_documento).Configuracao;
            var avisos = new List<string>();
            switch (pedido)
            {
                case IdCompletar:
                    if (CompletarFiadasCommand.Completar(app, Representantes.ToList(), mostrarResultado: true, out var completadas) == Result.Succeeded)
                        Replicar(completadas, configuracao, avisos, "completar");
                    break;
                case IdCompatibilizar:
                    Indicar(ModoDoIndicador.Aplicando, "…", "Compatibilizando o lote…");
                    if (new CompatibilizadorBlocos().Compatibilizar(app, Representantes.ToList()) == Result.Succeeded)
                        Replicar(Representantes, configuracao, avisos, "compatibilizar");
                    break;
                case IdArmar:
                    JFSForge.Revit.Commands.ArmadorDeParedes.AbrirParaLote(app, Representantes.Select(parede => parede.Id).ToList());
                    break;
                case IdFiadas:
                    LancarDeNovo(app, configuracao, avisos);
                    break;
                case IdEditar:
                    if (_vistaDaEdicao == null)
                        ComecarEdicao(app);
                    else
                        ConcluirEdicao(app, configuracao, avisos);
                    break;
                case "sair":
                    Sair(app, configuracao);
                    return;
            }

            _indicador?.Esconder();
            if (avisos.Count > 0)
                TaskDialog.Show(Titulo, string.Join("\n", avisos.Take(30)) + (avisos.Count > 30 ? $"\n… e outros {avisos.Count - 30}" : ""));
            AtualizarColmeia();
            VerSeAcabou();
        }

        /// <summary>Chamado pelo armador depois de processar paredes do lote: replica os grupos delas.</summary>
        internal void DepoisDeArmar(IEnumerable<Wall> armadas)
        {
            var configuracao = RepositorioDeConfiguracao.Carregar(_documento).Configuracao;
            var avisos = new List<string>();
            Replicar(armadas, configuracao, avisos, "armar");
            _indicador?.Esconder();
            if (avisos.Count > 0)
                TaskDialog.Show(Titulo, string.Join("\n", avisos.Take(30)));
            AtualizarColmeia();
            VerSeAcabou();
        }

        /// <summary>Replica na hora os grupos dos representantes processados (as cópias herdam também a etapa).</summary>
        private void Replicar(IEnumerable<Wall> processadas, ConfiguracaoPrimeiraFiada configuracao, List<string> avisos, string etapa)
        {
            var ids = processadas.Select(parede => parede.Id).ToHashSet();
            var comGrupo = _itens.Where(item => item.Familia != null && ids.Contains(item.Parede.Id)).ToList();
            if (comGrupo.Count == 0)
                return;

            using var grupo = new TransactionGroup(_documento, $"Lote · replicar {etapa}");
            grupo.Start();
            Indicar(ModoDoIndicador.Aplicando, $"0/{comGrupo.Count}", $"Replicando {etapa}…");
            for (var i = 0; i < comGrupo.Count; i++)
            {
                Progresso(i, comGrupo.Count, $"Replicando {etapa} · grupo {comGrupo[i].Familia!.Nome}");
                LancamentoAutomatico.ReplicarNaHora(_documento, comGrupo[i], LancamentoAutomatico.Copias(comGrupo[i]), configuracao, avisos);
            }
            _indicador?.Atualizar($"{comGrupo.Count}/{comGrupo.Count}", "Concluindo…");
            grupo.Assimilate();
        }

        /// <summary>Etapa refeita: 1ª + 2ª de novo no lote inteiro, na mesma ordem, replicando na hora.</summary>
        private void LancarDeNovo(UIApplication app, ConfiguracaoPrimeiraFiada configuracao, List<string> avisos)
        {
            using var grupo = new TransactionGroup(_documento, "Lote · 1ª + 2ª");
            grupo.Start();
            Indicar(ModoDoIndicador.Aplicando, $"0/{_itens.Count}", "Lançando a 1ª…");
            var feitos = 0;
            foreach (var item in _itens)
            {
                Progresso(feitos++, _itens.Count, $"1ª fiada · {NomesDasParedes.De(_documento, item.Parede.Id)}");
                var copias = LancamentoAutomatico.Copias(item);
                var resultado = EdicaoDeParede.Processar(_documento, item.Parede, configuracao, FiadasDaEdicao.Primeira, avisarSegundaAntiga: false, copias);
                if (resultado.Erro != null)
                {
                    avisos.Add($"{NomesDasParedes.De(_documento, item.Parede.Id)}: {resultado.Erro}");
                    continue;
                }
                using (var transacao = new Transaction(_documento, "Fluxo da parede · fiadas"))
                {
                    transacao.Start();
                    RepositorioDoFluxo.Concluir(_documento, new[] { item.Parede }, EtapaDaParede.Fiadas);
                    transacao.Commit();
                }
                LancamentoAutomatico.ReplicarNaHora(_documento, item, copias, configuracao, avisos);
            }
            // A 2ª de todas juntas no fim (ficou ótima com portas e janelas), e as cópias recebem a 2ª.
            LancamentoAutomatico.SegundaDeTodasEReplicar(_documento, _itens, configuracao, avisos, Progresso);
            grupo.Assimilate();
            FiadasMudaram.PrimeiraESegunda(app, _documento, Todas.ToList());
        }

        // ── Editar 1ª ──

        /// <summary>Esconde na vista ativa tudo o que não é das paredes processadas do lote (isolamento temporário).</summary>
        private void ComecarEdicao(UIApplication app)
        {
            var vista = app.ActiveUIDocument.ActiveView;
            var configuracao = RepositorioDeConfiguracao.Carregar(_documento).Configuracao;
            var visiveis = new List<ElementId>();
            foreach (var parede in Representantes)
            {
                visiveis.Add(parede.Id);
                visiveis.AddRange(ReplicadorDeFamilia.BlocosDaParede(_documento, parede, configuracao));
            }
            // O bloco é um modelo genérico com enrijecedores estruturais aninhados (compartilhados): eles são elementos à
            // parte e o isolamento esconderia a geometria deles. Entram junto, em todos os níveis.
            var pendentes = new Queue<ElementId>(visiveis);
            var todos = visiveis.ToHashSet();
            while (pendentes.Count > 0)
                if (_documento.GetElement(pendentes.Dequeue()) is FamilyInstance instancia)
                    foreach (var sub in instancia.GetSubComponentIds())
                        if (todos.Add(sub))
                            pendentes.Enqueue(sub);
            visiveis = todos.ToList();

            using (var transacao = new Transaction(_documento, "Lote · editar 1ª"))
            {
                transacao.Start();
                if (vista.IsTemporaryHideIsolateActive())
                    vista.DisableTemporaryViewMode(TemporaryViewMode.TemporaryHideIsolate);
                vista.IsolateElementsTemporary(visiveis);
                transacao.Commit();
            }
            _vistaDaEdicao = vista.Id;
            _janela.MarcarEtapa(IdEditar, "Edição em andamento: clique para concluir (replica os grupos e recria a 2ª)", comPendencia: false);
            _janela.Avisar("Editando a 1ª fiada", "Só as paredes do lote estão visíveis. Edite a 1ª e clique em Editar 1ª de novo para concluir.");
        }

        /// <summary>Concluir: recria a 2ª a partir da 1ª em todas as paredes processadas, replica os grupos e mostra tudo de novo.</summary>
        private void ConcluirEdicao(UIApplication app, ConfiguracaoPrimeiraFiada configuracao, List<string> avisos)
        {
            using (var grupo = new TransactionGroup(_documento, "Lote · concluir edição da 1ª"))
            {
                grupo.Start();
                Indicar(ModoDoIndicador.Aplicando, "…", "Concluindo a edição da 1ª…");
                // 2ª de todas juntas a partir da 1ª editada, e as cópias recebem 1ª e 2ª (mais abaixo, na mesma replicação).
                using (var transacao = new Transaction(_documento, "Fluxo da parede · fiadas"))
                {
                    transacao.Start();
                    RepositorioDoFluxo.Concluir(_documento, Representantes, EtapaDaParede.Fiadas);
                    transacao.Commit();
                }
                LancamentoAutomatico.SegundaDeTodasEReplicar(_documento, _itens, configuracao, avisos, Progresso);
                DesligarIsolamento();
                grupo.Assimilate();
            }
            FiadasMudaram.PrimeiraESegunda(app, _documento, Todas.ToList());
        }

        private void DesligarIsolamento()
        {
            if (_vistaDaEdicao == null)
                return;
            if (_documento.GetElement(_vistaDaEdicao) is View vista && vista.IsTemporaryHideIsolateActive())
            {
                using var transacao = new Transaction(_documento, "Lote · mostrar tudo");
                transacao.Start();
                vista.DisableTemporaryViewMode(TemporaryViewMode.TemporaryHideIsolate);
                transacao.Commit();
            }
            _vistaDaEdicao = null;
        }

        // ── Fim ──

        private void Sair(UIApplication app, ConfiguracaoPrimeiraFiada configuracao)
        {
            var pergunta = new TaskDialog(Titulo)
            {
                MainInstruction = "O lote vai acabar. Fechar mesmo?",
                MainContent = _vistaDaEdicao != null
                    ? "A edição da 1ª está em andamento: ela fica como está, sem replicar nos grupos nem recriar a 2ª."
                    : "As etapas que faltam podem ser feitas pelos botões da faixa, selecionando as paredes de novo.",
                CommonButtons = TaskDialogCommonButtons.Yes | TaskDialogCommonButtons.No,
                DefaultButton = TaskDialogResult.No,
            };
            if (pergunta.Show() != TaskDialogResult.Yes)
                return;
            DesligarIsolamento();
            Encerrar();
        }

        /// <summary>Lote acaba quando o armar está feito em todas as paredes.</summary>
        private void VerSeAcabou()
        {
            var fluxo = RepositorioDoFluxo.Carregar(_documento);
            if (Todas.All(parede => parede.IsValidObject && fluxo.Etapas(parede.UniqueId).Contains(EtapaDaParede.Armar)))
            {
                TaskDialog.Show(Titulo, "Lote concluído: todas as paredes estão armadas. A colmeia do lote vai fechar.");
                Encerrar();
            }
        }

        private void AoFecharDocumento(object? remetente, Autodesk.Revit.DB.Events.DocumentClosingEventArgs e)
        {
            if (e.Document.Equals(_documento))
                Encerrar();
        }

        private void Encerrar()
        {
            _aplicacao.Application.DocumentClosing -= AoFecharDocumento;
            try { _indicador?.Dispose(); } catch { /* enfeite */ }
            _indicador = null;
            if (ReferenceEquals(Ativa, this))
                Ativa = null;
            try { _janela.Close(); } catch { /* já fechada */ }
        }

        // ── Colmeia ──

        private void AtualizarColmeia()
        {
            var fluxo = RepositorioDoFluxo.Carregar(_documento);
            _janela.Limpar(animar: false);
            _elevacaoDaCelula.Clear();
            var elevacoes = RepositorioDeElevacoes.Carregar(_documento).Conjuntos.Where(c => c.Elevacao is not null).ToList();
            var comNome = _itens.Where(item => item.Parede.IsValidObject)
                .Select(item => (item, nome: NomesDasParedes.De(_documento, item.Parede.Id)))
                .OrderBy(par => ChaveNatural(par.nome), StringComparer.OrdinalIgnoreCase);
            foreach (var (item, nome) in comNome)
            {
                var conjunto = elevacoes.FirstOrDefault(c => c.Paredes.Contains(item.Parede.Id.Value));
                if (conjunto != null)
                    _elevacaoDaCelula[item.Parede.Id.Value.ToString()] = new ElementId(conjunto.Elevacao!.Value);
                var copias = Copias(item).Count;
                var etapas = Progresso(fluxo.Etapas(item.Parede.UniqueId));
                _janela.Adicionar(new CelulaDeEdicao(
                    item.Parede.Id.Value.ToString(),
                    item.Familia != null ? $"Grupo {item.Familia.Nome}" : "Parede",
                    nome,
                    item.Familia != null ? $"{nome} · grupo {item.Familia.Nome}" : nome,
                    item.Familia != null ? $"Representante de {copias + 1} paredes; as cópias recebem cada etapa na hora." : "Parede sem grupo.",
                    DominioDaEdicao.Fiadas, "lote", Etapas: etapas, ChaveDaParede: item.Parede.UniqueId), animar: false);
            }

            int SemEtapa(EtapaDaParede etapa) => Todas.Count(parede => parede.IsValidObject && !fluxo.Etapas(parede.UniqueId).Contains(etapa));
            void Marcar(string id, EtapaDaParede anterior, string nomeDaAnterior)
            {
                var faltam = SemEtapa(anterior);
                _janela.MarcarEtapa(id, faltam == 0 ? $"Pronto: {nomeDaAnterior} feito em todo o lote" : $"{faltam} parede(s) do lote ainda sem {nomeDaAnterior}", faltam > 0);
            }
            Marcar(IdCompletar, EtapaDaParede.Fiadas, "fiadas");
            Marcar(IdCompatibilizar, EtapaDaParede.Completar, "completar");
            Marcar(IdArmar, EtapaDaParede.Compatibilizar, "compatibilizar");

            // O próximo passo pulsa: concluir a edição, se ela está aberta; senão a primeira etapa que falta no lote.
            string? proximo = _vistaDaEdicao != null ? IdEditar
                : SemEtapa(EtapaDaParede.Completar) > 0 ? IdCompletar
                : SemEtapa(EtapaDaParede.Compatibilizar) > 0 ? IdCompatibilizar
                : SemEtapa(EtapaDaParede.Armar) > 0 ? IdArmar
                : null;
            _janela.DestacarEtapa(proximo);
        }

        /// <summary>Ordem alfabética com números em ordem de grandeza (PAR2 antes de PAR10).</summary>
        private static string ChaveNatural(string nome) =>
            System.Text.RegularExpressions.Regex.Replace(nome, @"\d+", numero => numero.Value.PadLeft(8, '0'));

        // ── Feedback de processamento (o mesmo indicador do editor de grupos, por cima do núcleo) ──

        private void Indicar(ModoDoIndicador modo, string? contador = null, string? linha = null)
        {
            try
            {
                (_indicador ??= new IndicadorDaColmeia()).Mostrar(modo, _janela.CentroDoNucleoNaTela, contador, linha);
            }
            catch (Exception)
            {
                // Feedback é enfeite: falhar aqui não pode atrapalhar a etapa.
            }
        }

        private void Progresso(int feitos, int total, string linha)
        {
            if (_indicador == null)
                Indicar(ModoDoIndicador.Aplicando);
            _indicador?.Atualizar(total > 0 ? $"{feitos}/{total}" : "…", linha);
        }

        private static EtapasFeitas Progresso(IEnumerable<EtapaDaParede> feitas) =>
            feitas.Aggregate(EtapasFeitas.Nenhuma, (soma, etapa) => soma | (EtapasFeitas)(1 << (int)etapa));
    }

    /// <summary>Executa no contexto da API o que a colmeia do lote pede.</summary>
    internal sealed class AcoesDoLote : IExternalEventHandler
    {
        public SessaoDoLote? Sessao { get; set; }
        public Queue<string> Pendentes { get; } = new();

        public void Execute(UIApplication app)
        {
            while (Pendentes.Count > 0)
            {
                var pedido = Pendentes.Dequeue();
                try
                {
                    Sessao?.Executar(app, pedido);
                }
                catch (Exception erro)
                {
                    TaskDialog.Show("Lote", $"Não foi possível concluir: {erro.Message}");
                }
            }
        }

        public string GetName() => "JFS Forge · Lote";
    }
}
