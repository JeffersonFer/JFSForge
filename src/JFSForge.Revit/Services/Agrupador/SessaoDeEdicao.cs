using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using JFSForge.Core.Agrupador;
using JFSForge.Core.Fluxo;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Revit.Domain;
using JFSForge.Revit.Services.Elevacoes;
using JFSForge.Revit.Services.Fluxo;
using JFSForge.Revit.Services.PrimeiraFiada;
using JFSForge.UI.Windows.Colmeia;

namespace JFSForge.Revit.Services.Agrupador
{
    /// <summary>
    /// Editor de grupos (G11, revisto 09/12 depois dos testes). Fica aberto até o <b>Sair</b> e trabalha em rodadas:
    /// edita → OK (replica) ou Cancelar (restaura) → nova rodada, com a colmeia zerada.
    /// - Vale para todos os grupos ao mesmo tempo e <b>não há mestra</b>: qualquer instância pode ser editada, com qualquer
    ///   ferramenta. No OK, cada grupo alterado é replicado a partir da instância <b>editada por último</b> na rodada (a
    ///   última vence: se duas instâncias do mesmo grupo mudaram, a edição da outra é sobrescrita).
    /// - Nada é pinado nem filtrado da seleção; nada abre sozinho: cada célula mostra a elevação da parede editada e o
    ///   duplo clique a abre.
    /// - Sair com edições pendentes pergunta: aplicar, descartar ou continuar.
    /// Transações do agrupador começam com "Agrupador ·" e não viram célula. Grupos com parede divergente ficam fora.
    /// </summary>
    internal sealed class SessaoDeEdicao
    {
        public const string Prefixo = "Agrupador ·";

        /// <summary>Distância máxima do eixo de uma parede para dizer que um bloco recém-criado é dela (cm).</summary>
        private const double AlcanceDoEixoCm = 30;

        public static SessaoDeEdicao? Ativa { get; private set; }

        public Document Documento => _documento;
        private bool _documentoFechando;

        private sealed record ParedeNaSessao(string Id, Wall Parede, FamiliaLida Familia, ElementId? Elevacao, string NomeDaElevacao, (XYZ A, XYZ B)? Eixo);

        private readonly UIApplication _aplicacao;
        private readonly Document _documento;
        private readonly ConfiguracaoPrimeiraFiada _configuracao;
        private readonly AcoesDaSessao _acoes = new();
        private readonly ExternalEvent _evento;
        private readonly JanelaDaColmeia _janela;

        // Estado da rodada (refeito a cada OK/Cancelar).
        private Dictionary<string, ParedeNaSessao> _paredes = new();

        /// <summary>Etapas no começo da rodada: o Cancelar devolve o fluxo junto com os blocos.</summary>
        private DadosDoFluxo? _fluxoDaRodada;
        private FotoDosGrupos? _foto;
        private LeituraDoAgrupador? _leitura;
        private string? _porQueNaoAplicou;
        private IndicadorDaColmeia? _indicador;
        private NomesDasParedes? _nomes;

        /// <summary>Cadeia (G10): nós mexidos por parede nesta rodada, as células da prévia e o OK em andamento.</summary>
        private readonly Dictionary<string, HashSet<double>> _alteracoes = new();
        private readonly List<string> _previa = new();
        private readonly Dictionary<ElementId, string> _aberturasForaDoGrupo = new();
        private bool _aplicando;
        private readonly Dictionary<string, string> _ultimaEditada = new(); // família (nome) → parede
        private readonly Dictionary<string, ElementId> _elevacaoDaCelula = new();
        private int _edicoes;

        private SessaoDeEdicao(UIApplication aplicacao, ConfiguracaoPrimeiraFiada configuracao)
        {
            _aplicacao = aplicacao;
            _documento = aplicacao.ActiveUIDocument.Document;
            _configuracao = configuracao;
            _acoes.Sessao = this;
            _evento = ExternalEvent.Create(_acoes);
            _janela = new JanelaDaColmeia(aplicacao.MainWindowHandle) { PermiteDesfazer = false };
            _janela.Confirmou += () => Pedir(AcaoDaSessao.Confirmar);
            _janela.Cancelou += () => Pedir(AcaoDaSessao.Cancelar);
            _janela.Saiu += () => Pedir(AcaoDaSessao.Sair);
            _janela.AbrirPedido += celula =>
            {
                if (_elevacaoDaCelula.TryGetValue(celula.Id, out var vista))
                    Pedir(AcaoDaSessao.AbrirElevacao, vista);
            };
        }

        /// <summary>Abre o editor (num contexto de comando). Devolve o motivo se não abriu.</summary>
        public static string? Iniciar(UIApplication aplicacao, ConfiguracaoPrimeiraFiada configuracao)
        {
            if (Ativa != null)
                return "O editor de grupos já está aberto.";

            var sessao = new SessaoDeEdicao(aplicacao, configuracao);
            if (!sessao.NovaRodada(out var bloqueadas))
                return "Nenhum grupo com repetições para editar" + (bloqueadas > 0 ? $" ({bloqueadas} com parede divergente)." : ".");

            aplicacao.Application.DocumentChanged += sessao.AoMudar;
            aplicacao.Application.DocumentClosing += sessao.AoFechar;
            sessao._janela.Show();
            BotaoDoEditor.Mostrar(ligado: true);
            Ativa = sessao;
            // Avisos do autocompletar passam para o editor (a colmeia só de avisos fecha).
            QuadroDeAvisos.Aberto?.Fechar();
            AvisosDasParedes.Mudou += sessao.AoMudarAvisos;
            sessao.MostrarAvisos();
            return null;
        }

        /// <summary>Lê os grupos de novo e tira a foto. False se não sobrou grupo editável.</summary>
        private bool NovaRodada(out int bloqueadas)
        {
            _foto?.Dispose();
            _foto = null;
            _ultimaEditada.Clear();
            _elevacaoDaCelula.Clear();
            _alteracoes.Clear();
            _previa.Clear();
            _aberturasForaDoGrupo.Clear();

            _paredes = LerParedes(out bloqueadas);
            if (_paredes.Count == 0)
                return false;

            _foto = FotoDosGrupos.Tirar(_aplicacao.Application, _documento, _paredes.Values.Select(p => p.Parede).ToList(), _configuracao);
            _fluxoDaRodada = RepositorioDoFluxo.Carregar(_documento);
            return true;
        }

        /// <summary>Famílias editáveis e as paredes delas, com a elevação de cada uma (para as mensagens e o duplo clique).</summary>
        private Dictionary<string, ParedeNaSessao> LerParedes(out int bloqueadas)
        {
            var leitura = LeitorDeFamilias.Ler(_documento, _configuracao, RepositorioDoAgrupador.Carregar(_documento));
            _leitura = leitura;
            _nomes = NomesDasParedes.Do(_documento);
            var familias = leitura.ComRepeticao.ToList();
            bloqueadas = familias.Count(f => f.Avaliada.Bloqueada);

            var elevacoes = RepositorioDeElevacoes.Carregar(_documento).Conjuntos.Where(c => c.Elevacao is not null).ToList();
            var paredes = new Dictionary<string, ParedeNaSessao>();
            foreach (var familia in familias.Where(f => !f.Avaliada.Bloqueada))
                foreach (var avaliada in familia.Avaliada.Paredes)
                {
                    if (!long.TryParse(avaliada.Id, out var valor) || _documento.GetElement(new ElementId(valor)) is not Wall parede)
                        continue;
                    var conjunto = elevacoes.FirstOrDefault(c => c.Paredes.Contains(valor));
                    var vista = conjunto == null ? null : _documento.GetElement(new ElementId(conjunto.Elevacao!.Value)) as View;
                    paredes[avaliada.Id] = new ParedeNaSessao(avaliada.Id, parede, familia, vista?.Id, vista?.Name ?? Nome(avaliada.Id), Eixo(parede));
                }
            return paredes;
        }

        private static (XYZ A, XYZ B)? Eixo(Wall parede) =>
            parede.Location is LocationCurve { Curve: { } curva } ? (curva.GetEndPoint(0), curva.GetEndPoint(1)) : null;

        /// <summary>
        /// Editar grupo do Revit com o editor aberto: ao Concluir, o Revit apaga e recria as paredes das outras instâncias
        /// (Ids novos). O editor relê as paredes e casa cada antiga com a nova pelo eixo (mesmos pontos), levando junto a
        /// foto, a "última editada", os nós da cadeia e o nome da elevação. A edição do grupo em si já vale para todas as
        /// instâncias (foi o próprio Revit que propagou): vira só uma célula informativa.
        /// </summary>
        private HashSet<string> Ressincronizar()
        {
            var antigas = _paredes.Values.ToList();
            var novas = LerParedes(out _);
            var deAntigaParaNova = new Dictionary<string, string>();
            foreach (var antiga in antigas)
            {
                if (novas.ContainsKey(antiga.Id) || antiga.Eixo is not { } eixo)
                {
                    if (novas.ContainsKey(antiga.Id))
                        deAntigaParaNova[antiga.Id] = antiga.Id;
                    continue;
                }
                var nova = novas.Values.FirstOrDefault(n => n.Eixo is { } e &&
                    ((e.A.IsAlmostEqualTo(eixo.A) && e.B.IsAlmostEqualTo(eixo.B)) || (e.A.IsAlmostEqualTo(eixo.B) && e.B.IsAlmostEqualTo(eixo.A))));
                if (nova == null)
                    continue;
                deAntigaParaNova[antiga.Id] = nova.Id;
                // O vínculo da elevação é pelo Id antigo: o nome que o usuário conhece vem junto.
                if (nova.Elevacao == null && antiga.Elevacao != null)
                    novas[nova.Id] = nova with { Elevacao = antiga.Elevacao, NomeDaElevacao = antiga.NomeDaElevacao };
            }

            _paredes = novas;
            foreach (var (familia, parede) in _ultimaEditada.ToList())
                if (deAntigaParaNova.TryGetValue(parede, out var nova))
                    _ultimaEditada[familia] = nova;
            foreach (var (parede, nos) in _alteracoes.ToList())
                if (deAntigaParaNova.TryGetValue(parede, out var nova) && nova != parede)
                {
                    _alteracoes.Remove(parede);
                    _alteracoes[nova] = nos;
                }
            _foto?.TrocarParedes(_paredes.Values.Select(p => p.Parede).ToList(), deAntigaParaNova);
            return antigas.Where(a => !deAntigaParaNova.TryGetValue(a.Id, out var nova) || nova != a.Id)
                .Select(a => a.Familia.Nome).ToHashSet();
        }

        private bool ParedesInvalidas() => _paredes.Values.Any(p => !p.Parede.IsValidObject);

        public void Pedir(AcaoDaSessao acao, ElementId? vista = null)
        {
            // Clicar de novo enquanto o pedido espera não enfileira outro (senão, ao liberar, o OK rodaria várias vezes).
            if (acao != AcaoDaSessao.AbrirElevacao && _acoes.Pendentes.Any(p => p.Acao == acao))
                return;
            _acoes.Pendentes.Enqueue((acao, vista));
            _evento.Raise();

            // O ExternalEvent só roda com o Revit livre: com um comando ativo (colocar porta/janela, desenhar parede…) o
            // clique fica esperando. Se não rodou logo, a colmeia diz por quê em vez de parecer travada.
            var espera = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
            espera.Tick += (_, _) =>
            {
                espera.Stop();
                if (_acoes.Pendentes.Count > 0)
                    Indicar(ModoDoIndicador.Ocupado);
            };
            espera.Start();
        }

        internal void PedidoComecou() => _indicador?.Esconder();

        /// <summary>Feedback de processamento por cima do núcleo (thread própria: anima mesmo com o Revit ocupado).</summary>
        private void Indicar(ModoDoIndicador modo, string? contador = null, string? linha = null)
        {
            try
            {
                (_indicador ??= new IndicadorDaColmeia()).Mostrar(modo, _janela.CentroDoNucleoNaTela, contador, linha);
            }
            catch (Exception)
            {
                // Feedback é enfeite: falhar aqui não pode atrapalhar o OK.
            }
        }

        // ── Aberturas fora do grupo ──

        private static bool EhAbertura(FamilyInstance instancia) =>
            instancia.Category?.Id.Value is (long)BuiltInCategory.OST_Doors or (long)BuiltInCategory.OST_Windows;

        private void AvisarAberturaForaDoGrupo(FamilyInstance abertura, ParedeNaSessao parede)
        {
            var id = "abertura-" + abertura.Id.Value;
            if (_aberturasForaDoGrupo.ContainsKey(abertura.Id))
                return;
            _aberturasForaDoGrupo[abertura.Id] = id;
            if (parede.Elevacao != null)
                _elevacaoDaCelula[id] = parede.Elevacao;
            var tipo = abertura.Category.Id.Value == (long)BuiltInCategory.OST_Doors ? "Porta" : "Janela";
            _janela.Adicionar(new CelulaDeEdicao(id, tipo, parede.NomeDaElevacao, $"{tipo} fora do grupo",
                $"A {tipo.ToLowerInvariant()} foi colocada só em {parede.NomeDaElevacao} (grupo {parede.Familia.Nome}). " +
                "Em parede de grupo, porta e janela se colocam pelo Editar grupo do Revit, para todas as instâncias " +
                "receberem. Desfaça (Ctrl+Z) e coloque de novo pelo Editar grupo — o OK fica bloqueado até lá.",
                DominioDaEdicao.Manual, parede.Familia.Nome, Rodape: $"{parede.NomeDaElevacao} · o OK não replica aberturas"));
        }

        private string DescreverAbertura(ElementId id) =>
            _documento.GetElement(id) is FamilyInstance abertura
                ? $"• {(EhAbertura(abertura) && abertura.Category.Id.Value == (long)BuiltInCategory.OST_Doors ? "Porta" : "Janela")} " +
                  $"{abertura.Symbol.FamilyName}: {abertura.Symbol.Name} em {(abertura.Host is Wall parede ? Nome(parede.Id.Value.ToString()) : "?")}"
                : "• (apagada)";

        /// <summary>Tira o aviso das aberturas que não existem mais (desfeitas) ou que entraram no grupo.</summary>
        private void ConferirAberturas()
        {
            foreach (var (abertura, celula) in _aberturasForaDoGrupo.ToList())
                if (_documento.GetElement(abertura) is not FamilyInstance instancia || instancia.GroupId != ElementId.InvalidElementId)
                {
                    _aberturasForaDoGrupo.Remove(abertura);
                    _elevacaoDaCelula.Remove(celula);
                    _janela.Remover(celula);
                }
        }

        // ── Eventos do Revit ──

        private void AoMudar(object? sender, DocumentChangedEventArgs e)
        {
            try
            {
                if (_foto == null || _aplicando || !e.GetDocument().Equals(_documento))
                    return;
                ConferirAberturas(); // Ctrl+Z da porta/janela some com o aviso dela
                if (ParedesInvalidas())
                {
                    // Concluir do Editar grupo (ou o Ctrl+Z dele): o Revit recriou paredes. Relê e segue a rodada.
                    foreach (var familia in Ressincronizar())
                    {
                        var id = (++_edicoes).ToString();
                        _janela.Adicionar(new CelulaDeEdicao(id, "Grupo", familia, $"Grupo {familia} editado no Revit",
                            "O Editar grupo do Revit já levou a mudança a todas as instâncias. O editor releu as paredes do " +
                            "grupo; as outras edições da rodada continuam valendo.",
                            DominioDaEdicao.Manual, familia, Rodape: $"Grupo {familia} · já aplicado pelo Revit"));
                    }
                    return;
                }
                if (e.Operation != UndoOperation.TransactionCommitted)
                    return;
                var nomes = e.GetTransactionNames();
                if (nomes.Any(n => n.StartsWith(Prefixo, StringComparison.Ordinal)))
                    return;

                // Porta/janela numa parede de grupo, fora do grupo: só aquela instância a recebe. Regra: abertura em
                // parede de grupo se coloca pelo Editar grupo do Revit (todas as instâncias recebem); o OK não replica.
                foreach (var id in e.GetAddedElementIds())
                    if (_documento.GetElement(id) is FamilyInstance abertura && EhAbertura(abertura)
                        && abertura.GroupId == ElementId.InvalidElementId
                        && abertura.Host is Wall hospedeira && _paredes.TryGetValue(hospedeira.Id.Value.ToString(), out var daAbertura))
                        AvisarAberturaForaDoGrupo(abertura, daAbertura);

                // Parede de grupo dona de cada mudança, na ordem em que aparecem; conta por parede.
                var porParede = new Dictionary<ParedeNaSessao, (int Criados, int Alterados, int Apagados)>();
                var soAco = true; // a transação só mexeu em aço: célula de Armar, qualquer que seja o nome (mover, apagar…)
                void Contar(ParedeNaSessao? parede, int criados, int alterados, int apagados, bool aco)
                {
                    if (parede == null) return;
                    soAco &= aco;
                    var atual = porParede.TryGetValue(parede, out var c) ? c : (0, 0, 0);
                    porParede[parede] = (atual.Item1 + criados, atual.Item2 + alterados, atual.Item3 + apagados);
                }
                var foto = _foto;
                ParedeNaSessao? DaFoto(ElementId id) => foto.ParedeDe(id) is { } p && _paredes.TryGetValue(p, out var w) ? w : null;

                foreach (var id in e.GetAddedElementIds())
                {
                    var el = _documento.GetElement(id);
                    if (el != null && RevitElementoIdentificador.IsBloco(el))
                        Contar(PelaPosicao(el), 1, 0, 0, aco: false);
                    else if (EhAco(el))
                        Contar(DonoDaBarra(el!), 1, 0, 0, aco: true);
                }
                foreach (var id in e.GetModifiedElementIds())
                {
                    if (_paredes.TryGetValue(id.Value.ToString(), out var daParede))
                        Contar(daParede, 0, 1, 0, aco: false);
                    else if (foto.Contem(id))
                    {
                        var el = _documento.GetElement(id);
                        Contar(DaFoto(id) ?? (EhAco(el) ? DonoDaBarra(el!) : PelaPosicao(el)), 0, 1, 0, EhAco(el));
                    }
                }
                foreach (var id in e.GetDeletedElementIds())
                    if (foto.Contem(id))
                        Contar(DaFoto(id), 0, 0, 1, foto.EhAco(id));
                if (porParede.Count == 0)
                    return;

                // Última vence: esta transação passa a ser a referência dos grupos que tocou.
                foreach (var parede in porParede.Keys)
                    _ultimaEditada[parede.Familia.Nome] = parede.Id;

                // Uma célula por parede; as outras da mesma transação nascem coladas na primeira.
                var nome = nomes.Count > 0 ? string.Join(" + ", nomes) : "Edição";
                var primeira = porParede.Keys.First();
                var fluxo = RepositorioDoFluxo.Carregar(_documento);
                var dominio = soAco && Dominio(nome) == DominioDaEdicao.Manual ? DominioDaEdicao.Armar : Dominio(nome);
                foreach (var (parede, (criados, alterados, apagados)) in porParede)
                {
                    var junto = parede == primeira ? null : primeira;
                    var id = (++_edicoes).ToString();
                    if (parede.Elevacao != null)
                        _elevacaoDaCelula[id] = parede.Elevacao;
                    _janela.Adicionar(new CelulaDeEdicao(
                        id, Rotulo(nome), parede.NomeDaElevacao, nome,
                        $"{criados} criado(s), {alterados} alterado(s), {apagados} apagado(s). Grupo {parede.Familia.Nome}.",
                        dominio, parede.Familia.Nome, junto?.Familia.Nome,
                        $"{parede.NomeDaElevacao}{(junto == null ? "" : $" · mesma edição que {junto.NomeDaElevacao}")} · duplo clique abre a elevação",
                        Progresso(fluxo.Etapas(parede.Parede.UniqueId)), parede.Parede.UniqueId));
                }

                // Cadeia: fiadas refeitas mexem nos nós da parede; outras etapas ficam no meio dela (só replicam).
                var mexeNosNos = Dominio(nome) == DominioDaEdicao.Fiadas;
                foreach (var parede in porParede.Keys)
                {
                    if (!_alteracoes.TryGetValue(parede.Id, out var nos))
                        _alteracoes[parede.Id] = nos = new HashSet<double>();
                    if (mexeNosNos && _leitura != null && _leitura.Nos.TryGetValue(parede.Id, out var daParede))
                        foreach (var no in daParede)
                            nos.Add(Math.Round(no.PosicaoCm, 1));
                }
                AtualizarPrevia(primeira.Familia.Nome);
            }
            catch (Exception)
            {
                // A colmeia é só o registro visual: uma falha aqui não pode atrapalhar a edição.
            }
        }

        private static bool EhAco(Element? elemento) =>
            elemento is FamilyInstance instancia && ArmadorDeParedes.ParametrosDoAco.EhAcoHorizontal(instancia);

        /// <summary>Barra nova: a parede da marca (cópia de uma barra marcada); sem marca, a parede onde ela está.</summary>
        private ParedeNaSessao? DonoDaBarra(Element barra) =>
            ArmadorDeParedes.DonoDoAco.Dono(barra) is { } dono && _paredes.Values.FirstOrDefault(p => p.Parede.IsValidObject && p.Parede.UniqueId == dono) is { } marcada
                ? marcada
                : PelaPosicao(barra);

        /// <summary>Bloco sem dono conhecido: a parede de grupo com o eixo mais perto (até <see cref="AlcanceDoEixoCm"/>).</summary>
        private ParedeNaSessao? PelaPosicao(Element? elemento)
        {
            if ((elemento?.Location as LocationPoint)?.Point is not { } ponto)
                return null;
            var alcance = LeitorDeParedes.EmUnidadesInternas(AlcanceDoEixoCm);
            return _paredes.Values
                .Select(p => (Parede: p, Distancia: (p.Parede.Location as LocationCurve)?.Curve is { } eixo
                    ? eixo.Distance(new XYZ(ponto.X, ponto.Y, eixo.GetEndPoint(0).Z))
                    : double.MaxValue))
                .Where(x => x.Distancia <= alcance)
                .OrderBy(x => x.Distancia)
                .Select(x => x.Parede)
                .FirstOrDefault();
        }

        /// <summary>Projeto fechado com o editor aberto: as edições da rodada ficam como estão (não replicadas).</summary>
        private void AoFechar(object? sender, DocumentClosingEventArgs e)
        {
            if (!e.Document.Equals(_documento))
                return;
            _documentoFechando = true;
            AvisosDasParedes.Esquecer(_documento);
            Encerrar();
        }


        // ── Avisos do autocompletar (persistem entre rodadas) ──

        private void AoMudarAvisos(Document documento)
        {
            if (documento.Equals(_documento))
                MostrarAvisos();
        }

        /// <summary>As células de alerta seguem a lista do projeto; o OK/Cancelar da rodada não as apaga.</summary>
        private void MostrarAvisos() => CelulasDeAviso.Sincronizar(_janela, _elevacaoDaCelula, _documento);

        // ── Ações (no contexto da API, via ExternalEvent) ──

        internal void Executar(UIApplication aplicacao, AcaoDaSessao acao, ElementId? vista)
        {
            if (_foto != null && ParedesInvalidas())
                Ressincronizar();
            ExecutarAcao(aplicacao, acao, vista);
        }

        private void ExecutarAcao(UIApplication aplicacao, AcaoDaSessao acao, ElementId? vista)
        {
            switch (acao)
            {
                case AcaoDaSessao.AbrirElevacao when vista != null && aplicacao.ActiveUIDocument?.Document.Equals(_documento) == true:
                    if (_documento.GetElement(vista) is View elevacao)
                        aplicacao.ActiveUIDocument.RequestViewChange(elevacao);
                    break;

                case AcaoDaSessao.Confirmar:
                    if (Aplicar())
                        Recomecar(aplicou: true);
                    else if (Perguntar("O OK não pôde ser aplicado", _porQueNaoAplicou,
                                 ("Descartar a rodada", "Volta as paredes como estavam (como o Cancelar)."),
                                 ("Continuar editando", "Fica como está; resolva e dê OK de novo.")) == 1)
                        Cancelar();
                    break;

                case AcaoDaSessao.Cancelar:
                    Cancelar();
                    break;

                case AcaoDaSessao.Sair:
                    Sair();
                    break;
            }
        }

        /// <summary>Cancelar: restaura a rodada; se o Revit recusar, oferece sair deixando como está (nunca fica preso).</summary>
        private void Cancelar()
        {
            var erro = TentarDescartar();
            if (erro == null)
            {
                Recomecar(aplicou: false);
                return;
            }
            var escolha = Perguntar("Não foi possível desfazer a rodada", erro,
                ("Aceitar como está e seguir", "As edições ficam no modelo (sem replicar) e começa uma rodada nova."),
                ("Sair do editor", "Fecha o editor deixando o modelo como está."),
                ("Continuar editando", null));
            if (escolha == 1)
                Recomecar(aplicou: false);
            else if (escolha == 2)
                Encerrar();
        }

        /// <summary>Sair: sempre há uma saída, mesmo quando aplicar ou descartar falham.</summary>
        private void Sair()
        {
            if (_janela.Pendentes == 0 && _ultimaEditada.Count == 0)
            {
                Encerrar();
                return;
            }
            var escolha = Perguntar($"{_janela.Pendentes} edição(ões) ainda não replicada(s)", null,
                ("Aplicar e sair", "Replica nos grupos (como o OK)."),
                ("Descartar e sair", "Volta as paredes como estavam (como o Cancelar)."),
                ("Sair sem replicar", "Fecha o editor deixando o modelo exatamente como está agora."),
                ("Continuar editando", null));
            switch (escolha)
            {
                case 1:
                    if (Aplicar())
                        break;
                    if (Perguntar("O OK não pôde ser aplicado", _porQueNaoAplicou,
                            ("Sair sem replicar", "Fecha o editor deixando o modelo como está."),
                            ("Continuar editando", null)) != 1)
                        return;
                    break;
                case 2:
                    if (TentarDescartar() is { } erro && Perguntar("Não foi possível desfazer a rodada", erro,
                            ("Sair sem desfazer", "Fecha o editor deixando o modelo como está."),
                            ("Continuar editando", null)) != 1)
                        return;
                    break;
                case 3:
                    break;
                default:
                    return;
            }
            Encerrar();
        }

        /// <summary>Descarta a rodada; devolve o motivo se o Revit recusou (nada muda nesse caso).</summary>
        private string? TentarDescartar()
        {
            try
            {
                Descartar();
                return null;
            }
            catch (Exception erro)
            {
                return erro.Message;
            }
        }

        /// <summary>TaskDialog com links; devolve 1, 2, 3… (o link escolhido) ou 0 (fechou).</summary>
        private static int Perguntar(string instrucao, string? conteudo, params (string Texto, string? Detalhe)[] opcoes)
        {
            var dialogo = new TaskDialog("Editor de grupos")
            {
                MainInstruction = instrucao,
                MainContent = conteudo ?? "",
                CommonButtons = TaskDialogCommonButtons.None,
            };
            var ids = new[] { TaskDialogCommandLinkId.CommandLink1, TaskDialogCommandLinkId.CommandLink2,
                TaskDialogCommandLinkId.CommandLink3, TaskDialogCommandLinkId.CommandLink4 };
            for (var i = 0; i < opcoes.Length && i < ids.Length; i++)
                if (opcoes[i].Detalhe is { } detalhe)
                    dialogo.AddCommandLink(ids[i], opcoes[i].Texto, detalhe);
                else
                    dialogo.AddCommandLink(ids[i], opcoes[i].Texto);
            return dialogo.Show() switch
            {
                TaskDialogResult.CommandLink1 => 1,
                TaskDialogResult.CommandLink2 => 2,
                TaskDialogResult.CommandLink3 => 3,
                TaskDialogResult.CommandLink4 => 4,
                _ => 0,
            };
        }

        /// <summary>
        /// OK: cada grupo alterado é replicado a partir da última instância editada dele; depois a cadeia (G10) refaz, na
        /// ordem planejada, as paredes que encostam nas outras instâncias nos nós mudados — e, se a refeita é de um grupo,
        /// replica esse grupo também. Tudo num TransactionGroup (um Ctrl+Z). False = cadeia bloqueada, nada aplicado.
        /// </summary>
        private bool Aplicar()
        {
            if (_foto == null)
                return true;
            ConferirAberturas();
            if (_aberturasForaDoGrupo.Count > 0)
            {
                _porQueNaoAplicou = $"{_aberturasForaDoGrupo.Count} porta(s)/janela(s) colocada(s) fora do grupo, só numa instância:\n" +
                    string.Join("\n", _aberturasForaDoGrupo.Keys.Select(DescreverAbertura)) +
                    "\n\nEm parede de grupo, porta e janela se colocam pelo Editar grupo do Revit. Desfaça (Ctrl+Z) e coloque " +
                    "de novo pelo Editar grupo, ou descarte a rodada (as aberturas fora do grupo saem junto).";
                return false;
            }
            var plano = PlanejarCadeia();
            if (plano is { Bloqueado: true })
            {
                _porQueNaoAplicou = "Nada foi replicado: a cadeia de alterações está bloqueada.\n\n" + string.Join("\n", plano.Bloqueios);
                return false;
            }

            var alteradas = _foto.ParedesAlteradas();
            var avisos = new List<string>(plano?.Avisos ?? Array.Empty<string>());
            var familiasAlteradas = _paredes.Values.Where(p => alteradas.Contains(p.Id)).Select(p => p.Familia).Distinct().ToList();
            var cadeia = plano?.Reprocessar ?? Array.Empty<ParedeParaReprocessar>();
            var total = familiasAlteradas.Count;
            var feitos = 0;
            Indicar(ModoDoIndicador.Aplicando, $"0/{total}", "Replicando…");

            _aplicando = true;
            using var grupo = new TransactionGroup(_documento, $"{Prefixo} replicar edições dos grupos");
            grupo.Start();
            try
            {
                using (var transacao = new Transaction(_documento, $"{Prefixo} replicar grupos"))
                {
                    transacao.Start();
                    foreach (var familia in familiasAlteradas)
                    {
                        var referencia = _ultimaEditada.TryGetValue(familia.Nome, out var ultima) && familia.Avaliada.Parede(ultima) != null
                            ? ultima
                            : familia.Avaliada.Paredes.First(p => alteradas.Contains(p.Id)).Id;
                        _indicador?.Atualizar($"{feitos}/{total}", $"Replicando · grupo {familia.Nome} a partir de {Nome(referencia)}");
                        Replicar(familia, referencia, avisos);
                        feitos++;
                    }
                    transacao.Commit();
                }

                // Cadeia só avisa (10/12, regra do usuário): refazer vizinhas sozinho criava fiadas em paredes não pedidas e
                // replicava grupos a partir de cópias. A parede fica como está; refeita à mão, ela segue os blocos em volta (D5).
                foreach (var reprocesso in cadeia)
                    avisos.Add($"{Nome(reprocesso.ParedeId)} pode ter ficado desencontrada no nó a {string.Join(", ", reprocesso.NosCm.Select(n => $"{n:0} cm"))} " +
                               $"({reprocesso.Motivo}). Ela não foi refeita: se precisar, refaça as fiadas dela.");

                _indicador?.Atualizar($"{total}/{total}", "Concluindo…");
                grupo.Assimilate();
            }
            catch (Exception erro)
            {
                if (grupo.HasStarted())
                    grupo.RollBack();
                _porQueNaoAplicou = $"A replicação foi desfeita (nada mudou) por um erro: {erro.Message}";
                return false;
            }
            finally
            {
                _aplicando = false;
                _indicador?.Esconder();
            }

            if (avisos.Count > 0)
                TaskDialog.Show("Editor de grupos", string.Join("\n", avisos));
            return true;
        }

        /// <summary>Replica o grupo a partir da parede de referência (transação aberta); as cópias herdam as etapas dela (G16).</summary>
        private void Replicar(FamiliaLida familia, string referencia, List<string> avisos)
        {
            avisos.AddRange(ReplicadorDeFamilia.Replicar(_documento, familia.Avaliada.ComReferencia(referencia), _configuracao).Avisos);
            if (ParedeDoModelo(referencia) is { } origem)
            {
                var copias = familia.Avaliada.Paredes.Where(p => p.Id != referencia).Select(p => ParedeDoModelo(p.Id)).OfType<Wall>().ToList();
                RepositorioDoFluxo.Copiar(_documento, origem, copias);
                // A referência está armada: as cópias receberam o aço dela, então o alerta "aço limpo" delas sai.
                if (ArmadorDeParedes.LimpadorDeParedes.AcosDaParede(_documento, origem).Count > 0)
                    AcoPelasFiadas.Armadas(_documento, copias.Append(origem));
            }
        }

        /// <summary>Uma parede da cadeia: refaz as fiadas dela com as vizinhas fixas (D5) e, se é de um grupo, replica o grupo.</summary>
        private void RefazerPelaCadeia(ParedeParaReprocessar reprocesso, List<string> avisos)
        {
            if (ParedeDoModelo(reprocesso.ParedeId) is not { } parede)
                return;

            // Cópia de grupo ainda sem a 2ª (ela só chega na replicação): vale a do grupo — se alguma parede dele tem a 2ª,
            // refaz 1ª e 2ª, senão a replicação a partir desta parede apagaria a 2ª do grupo inteiro.
            var doGrupo = _leitura?.ComRepeticao.FirstOrDefault(f => f.Avaliada.Parede(reprocesso.ParedeId) != null)?.Avaliada.Paredes
                .Select(p => ParedeDoModelo(p.Id)).OfType<Wall>().ToList() ?? new List<Wall>();
            if (doGrupo.All(outra => outra.Id != parede.Id))
                doGrupo.Add(parede);
            var segundaLida = ParedesDoComando.TentarLer(_documento, doGrupo, _configuracao, out _)?.BlocosDaFiada(2).PorParede;
            var tinhaSegunda = segundaLida != null && doGrupo.Any(outra => segundaLida.ContainsKey(LeitorDeParedes.IdDoEixo(outra)));
            var resultado = EdicaoDeParede.Processar(_documento, parede, _configuracao,
                tinhaSegunda ? FiadasDaEdicao.PrimeiraESegunda : FiadasDaEdicao.Primeira, avisarSegundaAntiga: false);
            if (resultado.Erro != null)
            {
                avisos.Add($"Cadeia — {Nome(reprocesso.ParedeId)} não foi refeita: {resultado.Erro}");
                return;
            }

            // Fiadas refeitas: o aço sai e, com a 2ª, o autocompletar completa — antes de replicar o grupo dela, para as
            // cópias levarem tudo junto. Os erros entram no relatório do OK.
            void Avisar(string texto) => avisos.Add($"Cadeia — {Nome(reprocesso.ParedeId)}: {texto}");
            if (tinhaSegunda)
                FiadasMudaram.PrimeiraESegunda(_aplicacao, _documento, new[] { parede }, Avisar);
            else
                FiadasMudaram.Primeira(_aplicacao, _documento, new[] { parede }, Avisar);

            using var transacao = new Transaction(_documento, $"{Prefixo} cadeia {Nome(reprocesso.ParedeId)}");
            transacao.Start();
            RepositorioDoFluxo.Concluir(_documento, new[] { parede }, EtapaDaParede.Fiadas);
            var familia = _leitura?.ComRepeticao.FirstOrDefault(f => f.Avaliada.Parede(reprocesso.ParedeId) != null);
            if (familia != null && !familia.Avaliada.Bloqueada)
                Replicar(familia, reprocesso.ParedeId, avisos);
            transacao.Commit();
        }

        /// <summary>Nome da elevação da parede — é assim que toda mensagem cita parede.</summary>
        private string Nome(string id) => _nomes?[id] ?? $"parede {id}";

        private Wall? ParedeDoModelo(string id) =>
            _paredes.TryGetValue(id, out var naSessao) ? naSessao.Parede
            : long.TryParse(id, out var valor) ? _documento.GetElement(new ElementId(valor)) as Wall
            : null;

        /// <summary>
        /// G10 sobre a rodada: cada grupo parte da última instância editada (sem mestra); os nós mexidos são os das
        /// paredes que tiveram fiadas refeitas. Null = nada para planejar.
        /// </summary>
        private PlanoDePropagacao? PlanejarCadeia()
        {
            if (_leitura == null || _alteracoes.Count == 0)
                return null;
            var familias = _leitura.ComRepeticao
                .Select(f => _ultimaEditada.TryGetValue(f.Nome, out var referencia) && f.Avaliada.Parede(referencia) != null
                    ? f.Avaliada.ComReferencia(referencia)
                    : f.Avaliada)
                .ToList();
            return CadeiaDePropagacao.Planejar(familias, _leitura.Nos,
                _alteracoes.Select(a => new AlteracaoDeParede(a.Key, a.Value.OrderBy(n => n).ToList())).ToList(), Nome);
        }

        /// <summary>Prévia da cadeia: as paredes que o OK vai refazer aparecem tracejadas, coladas no favo que as provocou.</summary>
        private void AtualizarPrevia(string favoDeOrigem)
        {
            foreach (var id in _previa)
            {
                _janela.Remover(id, animar: false);
                _elevacaoDaCelula.Remove(id);
            }
            _previa.Clear();

            var plano = PlanejarCadeia();
            if (plano == null)
                return;

            if (plano.Bloqueado)
            {
                const string id = "cadeia-bloqueio";
                _previa.Add(id);
                _janela.Adicionar(new CelulaDeEdicao(id, "Cadeia", "bloqueada", "A cadeia está bloqueada",
                    string.Join("\n", plano.Bloqueios), DominioDaEdicao.Manual, favoDeOrigem, favoDeOrigem,
                    "O OK não replica enquanto houver bloqueio"));
                return;
            }

            if (plano.Avisos.Count > 0)
            {
                const string id = "cadeia-sobrescrita";
                _previa.Add(id);
                _janela.Adicionar(new CelulaDeEdicao(id, "Cadeia", "última vence", "Instâncias que o OK vai sobrescrever",
                    string.Join("\n", plano.Avisos), DominioDaEdicao.Manual, favoDeOrigem, favoDeOrigem,
                    "Mais de uma instância do mesmo grupo foi editada: vale a última"));
            }

            foreach (var reprocesso in plano.Reprocessar)
            {
                var id = "cadeia-" + reprocesso.ParedeId;
                _paredes.TryGetValue(reprocesso.ParedeId, out var naSessao);
                var nome = naSessao?.NomeDaElevacao ?? Nome(reprocesso.ParedeId);
                if (naSessao?.Elevacao != null)
                    _elevacaoDaCelula[id] = naSessao.Elevacao;
                var nos = string.Join(", ", reprocesso.NosCm.Select(n => $"{n:0} cm"));
                var parede = ParedeDoModelo(reprocesso.ParedeId);
                _previa.Add(id);
                _janela.Adicionar(new CelulaDeEdicao(id, "Cadeia", nome, "Pode ficar desencontrada",
                    $"{reprocesso.Motivo}. Nó a {nos}.", DominioDaEdicao.Fiadas, naSessao?.Familia.Nome ?? reprocesso.ParedeId, favoDeOrigem,
                    $"{nome} · alcançada pela cadeia · não é refeita (refaça à mão se precisar)",
                    parede == null ? null : Progresso(RepositorioDoFluxo.Carregar(_documento).Etapas(parede.UniqueId)), parede?.UniqueId));
            }
        }

        /// <summary>Cancelar: as paredes voltam como estavam no começo da rodada.</summary>
        private void Descartar()
        {
            if (_foto == null)
                return;
            Indicar(ModoDoIndicador.Desfazendo);
            try
            {
                DescartarNoModelo();
            }
            finally
            {
                _indicador?.Esconder();
            }
        }

        private void DescartarNoModelo()
        {
            using var transacao = new Transaction(_documento, $"{Prefixo} descartar edições dos grupos");
            transacao.Start();
            // Portas/janelas postas fora do grupo nesta rodada também saem (elas não estão na foto, que é só de blocos).
            ConferirAberturas();
            if (_aberturasForaDoGrupo.Count > 0)
                _documento.Delete(_aberturasForaDoGrupo.Keys.ToList());
            _foto!.Restaurar();
            if (_fluxoDaRodada != null)
                RepositorioDoFluxo.Gravar(_documento, _fluxoDaRodada);
            if (transacao.Commit() != TransactionStatus.Committed)
                throw new InvalidOperationException("o Revit recusou a restauração (veja os avisos do Revit); o modelo ficou como estava.");
        }

        private void Recomecar(bool aplicou)
        {
            _janela.Concluir(aplicou);
            // A foto da rodada nova (cópia em documento na memória) também demora: o indicador segue até ela ficar pronta.
            Indicar(aplicou ? ModoDoIndicador.Aplicando : ModoDoIndicador.Desfazendo, "…", "Preparando a próxima rodada…");
            bool pronta;
            int bloqueadas;
            try
            {
                pronta = NovaRodada(out bloqueadas);
            }
            finally
            {
                _indicador?.Esconder();
            }
            if (pronta)
                MostrarAvisos();
            if (!pronta)
            {
                TaskDialog.Show("Editor de grupos", "Não sobrou grupo editável" +
                    (bloqueadas > 0 ? $" ({bloqueadas} com parede divergente)" : "") + ": o editor foi fechado.");
                Encerrar();
            }
            else if (bloqueadas > 0)
                TaskDialog.Show("Editor de grupos", $"{bloqueadas} grupo(s) com parede divergente ficaram fora do editor. " +
                    "Veja em Grupos › Agrupador avançado.");
        }

        /// <summary>Fecha o editor. Cada passo isolado: uma falha num não deixa o editor meio aberto (sem saída).</summary>
        private void Encerrar()
        {
            if (Ativa == this)
                Ativa = null;
            void Passo(Action acao) { try { acao(); } catch (Exception) { /* segue fechando */ } }
            Passo(() => _aplicacao.Application.DocumentChanged -= AoMudar);
            Passo(() => _aplicacao.Application.DocumentClosing -= AoFechar);
            Passo(() => _janela.Close());
            Passo(() => BotaoDoEditor.Mostrar(ligado: false));
            Passo(() => _foto?.Dispose());
            Passo(() => _indicador?.Dispose());
            Passo(() => AvisosDasParedes.Mudou -= AoMudarAvisos);
            // Avisos que sobraram voltam para a colmeia só de avisos (não ao fechar o projeto).
            if (!_documentoFechando && AvisosDasParedes.Do(_documento).Count > 0)
                Passo(() => QuadroDeAvisos.Abrir(_aplicacao, _documento));
            _foto = null;
        }

        private static string Rotulo(string nome)
        {
            var minusculo = nome.ToLowerInvariant();
            if (minusculo.Contains("nó")) return "Nó";
            if (minusculo.Contains("complet")) return "Completar";
            if (minusculo.Contains("2ª")) return "2ª fiada";
            if (minusculo.Contains("1ª")) return "1ª fiada";
            return nome;
        }

        /// <summary>Cor da célula = etapa do fluxo (G16) da ferramenta que gerou a transação; nós entram em fiadas.</summary>
        private static DominioDaEdicao Dominio(string nome)
        {
            var minusculo = nome.ToLowerInvariant();
            if (minusculo.Contains("complet")) return DominioDaEdicao.Completar;
            if (minusculo.Contains("compatibiliz")) return DominioDaEdicao.Compatibilizar;
            if (minusculo.Contains("arma") || minusculo.Contains("aço") || minusculo.Contains("verga") || minusculo.Contains("graute"))
                return DominioDaEdicao.Armar;
            if (minusculo.Contains("fiada") || minusculo.Contains("nó")) return DominioDaEdicao.Fiadas;
            return DominioDaEdicao.Manual;
        }

        private static EtapasFeitas Progresso(IEnumerable<EtapaDaParede> feitas) =>
            feitas.Aggregate(EtapasFeitas.Nenhuma, (soma, etapa) => soma | (EtapasFeitas)(1 << (int)etapa));
    }

    internal enum AcaoDaSessao { AbrirElevacao, Confirmar, Cancelar, Sair }

    /// <summary>Executa no contexto da API o que a colmeia pede.</summary>
    internal sealed class AcoesDaSessao : IExternalEventHandler
    {
        public SessaoDeEdicao? Sessao { get; set; }
        public Queue<(AcaoDaSessao Acao, ElementId? Vista)> Pendentes { get; } = new();

        public void Execute(UIApplication app)
        {
            while (Pendentes.Count > 0)
            {
                var (acao, vista) = Pendentes.Dequeue();
                try
                {
                    Sessao?.PedidoComecou();
                    Sessao?.Executar(app, acao, vista);
                }
                catch (Exception erro)
                {
                    TaskDialog.Show("Editor de grupos", $"Não foi possível concluir: {erro.Message}");
                }
            }
        }

        public string GetName() => "JFS Forge · Editor de grupos";
    }
}
