using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using FormaHex = System.Windows.Shapes.Path;

namespace JFSForge.UI.Windows.Colmeia
{
    /// <summary>Uma edição pendente do modo de edição (G11): vira uma célula da colmeia.</summary>
    /// <param name="Favo">Parede/família dona: células do mesmo favo nascem coladas.</param>
    /// <param name="FavoDeOrigem">Preenchido quando a edição veio da cadeia (G10): o favo que a provocou.</param>
    public sealed record CelulaDeEdicao(
        string Id, string Rotulo, string Parede, string Titulo, string Detalhe,
        DominioDaEdicao Dominio, string Favo, string? FavoDeOrigem = null, string? Rodape = null,
        EtapasFeitas? Etapas = null, string? ChaveDaParede = null)
    {
        public bool DaCadeia => FavoDeOrigem is not null;
    }

    /// <summary>Estado de interação de um hexágono (usado também para renderizar os estados no protótipo).</summary>
    public enum EstadoDoHexagono { Normal, Hover, Pressionado }

    /// <summary>
    /// Colmeia flutuante do agrupador (G15): janela WPF sem borda e transparente — só os hexágonos aparecem e os cliques
    /// entre eles passam para o Revit. No centro, o contador de edições com OK, Cancelar e Sair colados; as edições crescem em
    /// volta, agrupadas em favos. Arrasta-se pelo contador.
    /// Interação (sem sair do design system — tints suaves, sem brilho forte): hover cresce com mola, engrossa o contorno,
    /// clareia e acende o favo inteiro; pressionado afunda; célula nova dá um empurrãozinho nas vizinhas do favo; o
    /// contador pula a cada edição; OK suga as células para o centro (pisca teal), Cancelar murcha (pisca vermelho).
    /// </summary>
    public sealed class JanelaDaColmeia : Window
    {
        private const double Raio = 38;        // centro → vértice
        private const double Folga = 2.5;      // vão entre células
        private const double MargemLateral = 300; // espaço para o cartão de detalhe
        private const double MargemVertical = 140;

        private const double EscalaHover = 1.06;
        private const double EscalaPressionado = 0.93;
        private const double BrilhoHover = 0.06;
        private const double BrilhoPressionado = 0.12;
        private const double BrilhoDoFavo = 0.035;

        private static readonly Hex HexDoContador = new(0, 0);
        private static readonly Hex HexDoOk = new(1, 0);
        private static readonly Hex HexDoCancelar = new(-1, 0);
        private static readonly Hex HexDoSair = new(0, 1);

        private readonly GradeHexagonal _grade = new(new[] { HexDoContador, HexDoOk, HexDoCancelar, HexDoSair });
        private readonly Dictionary<string, (CelulaDeEdicao Celula, Hex Hex, FrameworkElement Visual)> _celulas = new();

        /// <summary>Etapas feitas por parede (chave da célula): os pontos e o pulso seguem o estado atual, não o da criação.</summary>
        private readonly Dictionary<string, EtapasFeitas> _progresso = new();
        private readonly Dictionary<string, (Panel Pontos, FormaHex Pulso)> _indicadores = new();
        private readonly Canvas _raiz = new() { Background = Brushes.Transparent };
        private readonly Canvas _mundo = new();
        private readonly FormaHex _contornos = new()
        {
            Stroke = TemaDaColmeia.ContornoDoFavo,
            StrokeThickness = 1.5,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            IsHitTestVisible = false,
        };
        private readonly Border _cartao;
        private readonly TextBlock _contador;
        private Grid _hexDoContador = null!;
        private Grid _hexDoOk = null!;
        private Grid _hexDoCancelar = null!;
        private Grid _hexDoSair = null!;
        private readonly Dictionary<string, Grid> _etapasDoLote = new();
        private TextBlock _rotuloDoContador = null!;
        private bool _soAvisos;

        public event Action? Confirmou;
        public event Action? Cancelou;

        /// <summary>Hexágono Sair: fechar o editor (quem usa decide o que fazer com edições pendentes).</summary>
        public event Action? Saiu;
        public event Action<CelulaDeEdicao>? DesfazerPedido;

        /// <summary>Duplo clique numa célula: abrir a vista dela (no agrupador, a elevação da parede).</summary>
        public event Action<CelulaDeEdicao>? AbrirPedido;

        /// <summary>Mouse sobre uma edição (null ao sair): o Revit acende a parede dela.</summary>
        public event Action<CelulaDeEdicao?>? Destacar;

        /// <summary>Modo lote: clique num botão de etapa (id da etapa).</summary>
        public event Action<string>? EtapaPedida;

        public JanelaDaColmeia(IntPtr dono = default)
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Title = "JFS Forge · Edição dos grupos";
            Width = 2 * MargemLateral + 4 * Raio;
            Height = 2 * MargemVertical + 4 * Raio;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            if (dono != IntPtr.Zero)
                new WindowInteropHelper(this).Owner = dono;

            // Fundo transparente de verdade (sem pintar o Canvas raiz) para o clique atravessar entre as células.
            _raiz.Background = null;
            _raiz.Children.Add(_mundo);
            Content = _raiz;

            _contador = Texto("0", 20, TemaDaColmeia.TextoForte, FontWeights.Medium);
            CriarNucleo();
            _cartao = CriarCartao();
            Panel.SetZIndex(_contornos, 10);
            Panel.SetZIndex(_cartao, 20);
            _mundo.Children.Add(_contornos);
            _mundo.Children.Add(_cartao);
            AtualizarContador(animar: false);
            Reposicionar();
        }

        /// <summary>
        /// Colmeia só de avisos (agrupador desligado ou editor fechado): sem OK nem Cancelar — não há rodada —, o contador
        /// conta os alertas e o selo embaixo dele diz em que modo está (ex.: "agrupador desligado").
        /// </summary>
        public void ModoSoAvisos(string selo)
        {
            _soAvisos = true;
            _hexDoOk.Visibility = Visibility.Collapsed;
            _hexDoCancelar.Visibility = Visibility.Collapsed;
            _rotuloDoContador.Text = selo;
            _rotuloDoContador.Foreground = TemaDaColmeia.Alerta;
            _rotuloDoContador.TextWrapping = TextWrapping.Wrap;
            _rotuloDoContador.TextAlignment = TextAlignment.Center;
            _rotuloDoContador.FontSize = 9.5;
            _rotuloDoContador.LineHeight = 11;
            _contador.FontSize = Math.Min(_contador.FontSize, 22);
            _rotuloDoContador.MaxWidth = Math.Sqrt(3) * Raio - 10;
            _hexDoContador.ToolTip = $"{selo} · arraste para mover";
            AtualizarContador(animar: false);
        }

        /// <summary>Edições da rodada (alertas não são edição: não contam).</summary>
        /// <summary>
        /// Colmeia do lote (fluxo por lote, docs/fluxo-por-lote.md): sem OK nem Cancelar; em volta do núcleo, os botões das
        /// etapas no sentido horário a partir do alto, e o Sair à esquerda. As células são as paredes do lote.
        /// </summary>
        public void ModoLote(IReadOnlyList<(string Id, string Icone, string Rotulo, string Dica, DominioDaEdicao Dominio)> etapas)
        {
            Title = "JFS Forge · Lote";
            _rotuloDoContador.Text = "paredes";
            _hexDoOk.Visibility = Visibility.Collapsed;
            _hexDoCancelar.Visibility = Visibility.Collapsed;
            Posicionar(_hexDoSair, HexDoCancelar);

            var posicoes = new[] { new Hex(0, -1), new Hex(1, -1), new Hex(1, 0), new Hex(0, 1), new Hex(-1, 1) };
            for (var i = 0; i < etapas.Count && i < posicoes.Length; i++)
            {
                var (id, icone, rotulo, dica, dominio) = etapas[i];
                var (tom, tint) = TemaDaColmeia.DoDominio(dominio);
                var botao = Botao(tint, tom, tom, icone, rotulo, () => EtapaPedida?.Invoke(id));
                botao.ToolTip = dica;
                _grade.Reservar(posicoes[i]);
                Posicionar(botao, posicoes[i]);
                _mundo.Children.Add(botao);
                _etapasDoLote[id] = botao;
            }
        }

        /// <summary>Modo lote: a dica do botão da etapa (o que está pendente antes dela) e se ele parece "em espera".</summary>
        public void MarcarEtapa(string id, string dica, bool comPendencia)
        {
            if (!_etapasDoLote.TryGetValue(id, out var botao))
                return;
            botao.ToolTip = dica;
            botao.Opacity = comPendencia ? 0.55 : 1;
        }

        /// <summary>
        /// Modo lote: o botão do próximo passo pulsa (um brilho no tom da etapa, sem mexer no tamanho, que é do hover).
        /// Null apaga o pulso de todos.
        /// </summary>
        public void DestacarEtapa(string? id)
        {
            foreach (var (chave, botao) in _etapasDoLote)
            {
                if (chave != id)
                {
                    botao.Effect = null;
                    continue;
                }
                var cor = (Partes(botao).Forma.Stroke as SolidColorBrush)?.Color ?? Colors.White;
                var brilho = new DropShadowEffect { Color = cor, ShadowDepth = 0, BlurRadius = 18, Opacity = 0 };
                botao.Effect = brilho;
                botao.Opacity = 1;
                if (SystemParameters.ClientAreaAnimation)
                {
                    var pulso = new DoubleAnimation(0.15, 0.95, TimeSpan.FromMilliseconds(850))
                    {
                        AutoReverse = true,
                        RepeatBehavior = RepeatBehavior.Forever,
                        EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
                    };
                    brilho.BeginAnimation(DropShadowEffect.OpacityProperty, pulso);
                    brilho.BeginAnimation(DropShadowEffect.BlurRadiusProperty,
                        new DoubleAnimation(12, 26, TimeSpan.FromMilliseconds(850)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
                }
                else
                    brilho.Opacity = 0.8;
            }
        }

        public int Pendentes => _celulas.Values.Count(c => c.Celula.Dominio != DominioDaEdicao.Alerta);

        /// <summary>Alertas na colmeia (ex.: paredes que o autocompletar pulou).</summary>
        public int Alertas => _celulas.Values.Count(c => c.Celula.Dominio == DominioDaEdicao.Alerta);

        public bool Tem(string id) => _celulas.ContainsKey(id);

        /// <summary>Centro do contador na tela (DIPs): o indicador de processamento se desenha em volta dele.</summary>
        public Point CentroDoNucleoNaTela => new(Left + Width / 2, Top + Height / 2);

        internal const double RaioDoHex = Raio;
        internal const double FolgaDoHex = Folga;

        /// <summary>Clicar numa célula pede para desfazer aquela edição. Desligado = a célula só mostra o detalhe.</summary>
        public bool PermiteDesfazer { get; set; } = true;

        public void Adicionar(CelulaDeEdicao celula, bool animar = true)
        {
            var hex = _grade.Ocupar(celula.Favo, celula.FavoDeOrigem);
            var visual = CriarCelula(celula);
            Posicionar(visual, hex);
            _mundo.Children.Insert(0, visual);
            _celulas[celula.Id] = (celula, hex, visual);
            AtualizarContador(animar);
            DesenharContornos();
            Reposicionar();
            if (!animar)
                return;

            Nascer(visual);
            // A célula "gruda" no favo: as vizinhas do mesmo favo recebem um empurrãozinho logo depois.
            foreach (var vizinho in hex.Vizinhos())
                if (_grade.FavoDe(vizinho) == celula.Favo && _celulas.Values.FirstOrDefault(c => c.Hex.Equals(vizinho)).Visual is { } colada)
                    Pulsar(colada, 1.045, atrasoMs: 140);
        }

        public void Remover(string id, bool animar = true)
        {
            _indicadores.Remove(id);
            if (!_celulas.Remove(id, out var item))
                return;
            _grade.Liberar(item.Hex);
            AtualizarContador(animar);
            DesenharContornos();
            EsconderDetalhe();

            if (!animar)
            {
                _mundo.Children.Remove(item.Visual);
                return;
            }
            Sumir(item.Visual, TimeSpan.Zero, 0.6, 0, 0, TimeSpan.FromMilliseconds(180), null);
        }

        /// <summary>Fim da rodada sem efeito de conclusão: todas as células somem e o contador volta a zero.</summary>
        public void Limpar(bool animar = true)
        {
            foreach (var id in _celulas.Keys.ToList())
                Remover(id, animar);
        }

        /// <summary>
        /// Fim da rodada com efeito. Aplicou (OK): as células são sugadas para o contador, da mais perto para a mais longe,
        /// e o contador pisca teal. Descartou (Cancelar): murcham de fora para dentro e o contador pisca vermelho.
        /// </summary>
        public void Concluir(bool aplicou)
        {
            EsconderDetalhe();
            var itens = _celulas.Values
                .Select(c => (c.Visual, Centro: c.Hex.Centro(Raio)))
                .OrderBy(c => Math.Sqrt(c.Centro.X * c.Centro.X + c.Centro.Y * c.Centro.Y) * (aplicou ? 1 : -1))
                .ToList();
            foreach (var (_, hex, _) in _celulas.Values)
                _grade.Liberar(hex);
            _celulas.Clear();
            _indicadores.Clear();
            _progresso.Clear();
            DesenharContornos();
            AtualizarContador(animar: false);

            var passo = Math.Max(8, Math.Min(28, 360.0 / Math.Max(1, itens.Count)));
            for (var i = 0; i < itens.Count; i++)
            {
                var (visual, centro) = itens[i];
                Panel.SetZIndex(visual, 0);
                var atraso = TimeSpan.FromMilliseconds(i * passo);
                if (aplicou)
                    Sumir(visual, atraso, 0.25, -centro.X, -centro.Y, TimeSpan.FromMilliseconds(260), new CubicEase { EasingMode = EasingMode.EaseIn });
                else
                    Sumir(visual, atraso, 0.4, 0, 0, TimeSpan.FromMilliseconds(200), new QuadraticEase { EasingMode = EasingMode.EaseIn });
            }

            var fim = TimeSpan.FromMilliseconds(itens.Count * passo + (aplicou ? 220 : 120));
            var cor = ((SolidColorBrush)(aplicou ? TemaDaColmeia.Destaque : TemaDaColmeia.Erro)).Color;
            Piscar(_hexDoContador, cor, fim);
            Pulsar(_hexDoContador, aplicou ? 1.14 : 1.08, atrasoMs: fim.TotalMilliseconds);
        }

        /// <summary>Mostra o cartão de detalhe de uma edição (o mesmo do passar o mouse).</summary>
        public void MostrarDetalhe(string id)
        {
            if (_celulas.TryGetValue(id, out var item))
                MostrarDetalhe(item.Celula, item.Hex);
        }

        /// <summary>
        /// Recado do núcleo (ex.: "o Revit está ocupado"), no cartão ao lado do contador. Null esconde. Some sozinho quando
        /// o mouse passa por uma célula (o cartão volta a ser o detalhe dela).
        /// </summary>
        public void Avisar(string? titulo, string texto = "")
        {
            if (titulo == null)
            {
                EsconderDetalhe();
                return;
            }
            MostrarDetalhe(new CelulaDeEdicao("nucleo-aviso", "", "", titulo, texto, DominioDaEdicao.Manual, "nucleo",
                Rodape: "Editor de grupos"), HexDoOk);
        }

        /// <summary>Põe uma célula num estado de interação sem o mouse (protótipo/documentação).</summary>
        public void SimularEstado(string id, EstadoDoHexagono estado)
        {
            if (!_celulas.TryGetValue(id, out var item))
                return;
            var partes = Partes(item.Visual);
            Aplicar(partes, estado, instantaneo: true);
            if (estado != EstadoDoHexagono.Normal)
                AcenderFavo(item.Celula, true, instantaneo: true);
        }

        // ── Núcleo: contador, OK, Cancelar, Sair ──

        private void CriarNucleo()
        {
            _hexDoContador = Hexagono(TemaDaColmeia.SuperficieElevada, null, TemaDaColmeia.BordaForte, tracejado: false);
            _rotuloDoContador = Texto("edições", 11, TemaDaColmeia.TextoFraco);
            _hexDoContador.Children.Add(Empilhar(_contador, _rotuloDoContador));
            _hexDoContador.Cursor = Cursors.SizeAll;
            _hexDoContador.ToolTip = "Arraste para mover";
            Interativo(_hexDoContador, pressiona: false);
            _hexDoContador.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
            Posicionar(_hexDoContador, HexDoContador);

            _hexDoOk = Botao(TemaDaColmeia.DestaqueSuave, TemaDaColmeia.Destaque, TemaDaColmeia.DestaqueTexto, "✓", "OK",
                () => Confirmou?.Invoke());
            Posicionar(_hexDoOk, HexDoOk);

            _hexDoCancelar = Botao(TemaDaColmeia.ErroSuave, TemaDaColmeia.Erro, TemaDaColmeia.Erro, "✕", "Cancelar",
                () => Cancelou?.Invoke());
            Posicionar(_hexDoCancelar, HexDoCancelar);

            var sair = _hexDoSair = Botao(TemaDaColmeia.SuperficieElevada, TemaDaColmeia.BordaForte, TemaDaColmeia.TextoFraco, "⏻", "Sair",
                () => Saiu?.Invoke());
            Posicionar(sair, HexDoSair);

            _mundo.Children.Add(_hexDoContador);
            _mundo.Children.Add(_hexDoOk);
            _mundo.Children.Add(_hexDoCancelar);
            _mundo.Children.Add(sair);
        }

        private Grid Botao(Brush tint, Brush contorno, Brush tom, string icone, string rotulo, Action aoClicar)
        {
            var botao = Hexagono(TemaDaColmeia.Superficie, tint, contorno, tracejado: false);
            botao.Children.Add(Empilhar(Texto(icone, 16, tom, FontWeights.Medium), Texto(rotulo, 11, tom, FontWeights.Medium)));
            botao.Cursor = Cursors.Hand;
            Interativo(botao, pressiona: true);
            botao.MouseLeftButtonUp += (_, _) => aoClicar();
            return botao;
        }

        // ── Células de edição ──

        private Grid CriarCelula(CelulaDeEdicao celula)
        {
            var (tom, tint) = TemaDaColmeia.DoDominio(celula.Dominio);
            var visual = Hexagono(TemaDaColmeia.Superficie, tint, tom, celula.DaCadeia);
            visual.Children.Add(Empilhar(
                Texto(celula.Rotulo, 11, TemaDaColmeia.TextoForte, FontWeights.Medium),
                Texto(celula.Parede, 11, TemaDaColmeia.TextoFraco)));
            visual.Cursor = Cursors.Hand;
            Interativo(visual, pressiona: true);
            CriarIndicadores(celula, visual, tom);

            visual.MouseEnter += (_, _) =>
            {
                if (_celulas.TryGetValue(celula.Id, out var item))
                    MostrarDetalhe(celula, item.Hex);
                AcenderFavo(celula, true);
                Destacar?.Invoke(celula);
            };
            visual.MouseLeave += (_, _) =>
            {
                EsconderDetalhe();
                AcenderFavo(celula, false);
                Destacar?.Invoke(null);
            };
            visual.MouseLeftButtonUp += (_, _) => { if (PermiteDesfazer) DesfazerPedido?.Invoke(celula); };
            visual.MouseLeftButtonDown += (_, e) =>
            {
                if (e.ClickCount != 2)
                    return;
                AbrirPedido?.Invoke(celula);
                e.Handled = true;
            };
            return visual;
        }

        private EtapasFeitas? EtapasDe(CelulaDeEdicao celula) =>
            celula.ChaveDaParede != null && _progresso.TryGetValue(celula.ChaveDaParede, out var atual) ? atual : celula.Etapas;

        /// <summary>Quatro pontos no pé do hexágono (cheio = feita, vazado = pendente, no tom da etapa) e o pulso suave.</summary>
        private void CriarIndicadores(CelulaDeEdicao celula, Grid visual, Brush tom)
        {
            var largura = Math.Sqrt(3) * Raio;
            if (celula.Dominio == DominioDaEdicao.Alerta)
            {
                // Alerta: pulso forte e contínuo — tem que ser visto de longe (docs/autocompletar.md).
                var alerta = new FormaHex
                {
                    Data = GeometriaDoHexagono(Raio - Folga, largura / 2, Raio),
                    Fill = tom,
                    Opacity = 0,
                    IsHitTestVisible = false,
                };
                visual.Children.Insert(1, alerta);
                alerta.BeginAnimation(OpacityProperty, new DoubleAnimation(0.04, 0.34, TimeSpan.FromMilliseconds(750))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
                });
                return;
            }

            if (celula.ChaveDaParede != null && celula.Etapas is { } novas)
                _progresso[celula.ChaveDaParede] = novas;
            if (EtapasDe(celula) is not { } etapas)
                return;

            var pulso = new FormaHex
            {
                Data = GeometriaDoHexagono(Raio - Folga, largura / 2, Raio),
                Fill = tom,
                Opacity = 0,
                IsHitTestVisible = false,
            };
            visual.Children.Insert(1, pulso);

            var pontos = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 13),
                IsHitTestVisible = false,
            };
            visual.Children.Add(pontos);
            _indicadores[celula.Id] = (pontos, pulso);
            MostrarProgresso(pontos, pulso, etapas);

            // Estado novo da parede vale para as células antigas dela também.
            if (celula.ChaveDaParede != null && celula.Etapas is not null)
                foreach (var (outra, _, _) in _celulas.Values)
                    if (outra.Id != celula.Id && outra.ChaveDaParede == celula.ChaveDaParede && _indicadores.TryGetValue(outra.Id, out var dela))
                        MostrarProgresso(dela.Pontos, dela.Pulso, etapas);
        }

        private static void MostrarProgresso(Panel pontos, FormaHex pulso, EtapasFeitas etapas)
        {
            pontos.Children.Clear();
            foreach (var (etapa, nome, tom) in TemaDaColmeia.Etapas)
            {
                var feita = etapas.HasFlag(etapa);
                pontos.Children.Add(new Ellipse
                {
                    Width = 5.5, Height = 5.5, Margin = new Thickness(2, 0, 2, 0),
                    Fill = feita ? tom : null, Stroke = tom, StrokeThickness = feita ? 0 : 1,
                    ToolTip = nome,
                });
            }

            // Pulso bem suave enquanto a parede não estiver finalizada.
            if ((etapas & EtapasFeitas.Todas) == EtapasFeitas.Todas)
            {
                pulso.BeginAnimation(OpacityProperty, null);
                pulso.Opacity = 0;
                return;
            }
            pulso.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 0.09, TimeSpan.FromMilliseconds(1300))
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
            });
        }

        /// <summary>As outras células do mesmo favo clareiam junto: mostra de relance o que é daquela parede/grupo.</summary>
        private void AcenderFavo(CelulaDeEdicao celula, bool acender, bool instantaneo = false)
        {
            foreach (var (outra, _, visual) in _celulas.Values)
                if (outra.Id != celula.Id && outra.Favo == celula.Favo)
                    Animar(Partes(visual).Brilho, OpacityProperty, acender ? BrilhoDoFavo : 0, instantaneo ? 0 : 160);
        }

        // ── Peças do hexágono e estados ──

        /// <summary>Partes animáveis de um hexágono, guardadas no Tag do Grid.</summary>
        private sealed record PartesDoHexagono(FormaHex Forma, FormaHex Brilho, ScaleTransform Escala, TranslateTransform Deslocamento, double Espessura);

        private static PartesDoHexagono Partes(FrameworkElement visual) => (PartesDoHexagono)visual.Tag;

        /// <summary>Hover (cresce, clareia, contorno mais grosso, fica por cima) e, se <paramref name="pressiona"/>, afunda no clique.</summary>
        private static void Interativo(Grid visual, bool pressiona)
        {
            var partes = Partes(visual);
            var pressionado = false;
            visual.MouseEnter += (_, _) => Aplicar(partes, pressionado ? EstadoDoHexagono.Pressionado : EstadoDoHexagono.Hover);
            visual.MouseLeave += (_, _) => { pressionado = false; Aplicar(partes, EstadoDoHexagono.Normal); };
            if (!pressiona)
                return;
            visual.PreviewMouseLeftButtonDown += (_, _) => { pressionado = true; Aplicar(partes, EstadoDoHexagono.Pressionado); };
            visual.PreviewMouseLeftButtonUp += (_, _) => { pressionado = false; Aplicar(partes, EstadoDoHexagono.Hover); };
        }

        private static void Aplicar(PartesDoHexagono partes, EstadoDoHexagono estado, bool instantaneo = false)
        {
            var (escala, brilho, espessura, ms) = estado switch
            {
                EstadoDoHexagono.Hover => (EscalaHover, BrilhoHover, partes.Espessura + 1, 200),
                EstadoDoHexagono.Pressionado => (EscalaPressionado, BrilhoPressionado, partes.Espessura + 1, 90),
                _ => (1.0, 0.0, partes.Espessura, 180),
            };
            if (instantaneo)
                ms = 0;
            IEasingFunction suavizacao = estado == EstadoDoHexagono.Pressionado
                ? new QuadraticEase { EasingMode = EasingMode.EaseOut }
                : new BackEase { Amplitude = 0.45, EasingMode = EasingMode.EaseOut };
            Animar(partes.Escala, ScaleTransform.ScaleXProperty, escala, ms, suavizacao);
            Animar(partes.Escala, ScaleTransform.ScaleYProperty, escala, ms, suavizacao);
            Animar(partes.Brilho, OpacityProperty, brilho, ms);
            partes.Forma.StrokeThickness = espessura;
            // "Levanta" o hexágono: sombra difusa na cor do contorno, só na forma (o texto fica nítido).
            partes.Forma.Effect = estado == EstadoDoHexagono.Hover && partes.Forma.Stroke is SolidColorBrush contorno
                ? new DropShadowEffect { Color = contorno.Color, BlurRadius = 16, ShadowDepth = 0, Opacity = 0.45 }
                : null;
            if (partes.Forma.Parent is Grid grid)
                Panel.SetZIndex(grid, estado == EstadoDoHexagono.Normal ? 0 : 5); // crescido, fica por cima das vizinhas
        }

        /// <summary>Hexágono opaco (fundo + tint do tom) com contorno hairline; o conteúdo vai por cima.</summary>
        private static Grid Hexagono(Brush fundo, Brush? tint, Brush contorno, bool tracejado)
        {
            var largura = Math.Sqrt(3) * Raio;
            var escala = new ScaleTransform(1, 1);
            var deslocamento = new TranslateTransform();
            var grid = new Grid
            {
                Width = largura,
                Height = 2 * Raio,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new TransformGroup { Children = { escala, deslocamento } },
            };

            var geometria = GeometriaDoHexagono(Raio - Folga, largura / 2, Raio);

            // Forma com contorno, preenchida com o tint do tom. Embaixo dela (ZIndex -1), o mesmo hexágono opaco: o tint
            // é translúcido e a janela é transparente. Por cima, o "brilho" (branco translúcido) dos estados de interação.
            var forma = new FormaHex
            {
                Data = geometria,
                Fill = tint ?? fundo,
                Stroke = contorno,
                StrokeThickness = 1,
                StrokeDashArray = tracejado ? new DoubleCollection { 3, 2 } : null,
                StrokeLineJoin = PenLineJoin.Round,
            };
            grid.Children.Add(forma);
            if (tint is not null)
            {
                var opaco = new FormaHex { Data = geometria, Fill = fundo };
                Panel.SetZIndex(opaco, -1);
                grid.Children.Add(opaco);
            }
            var brilho = new FormaHex { Data = geometria, Fill = Brushes.White, Opacity = 0, IsHitTestVisible = false };
            grid.Children.Add(brilho);
            grid.Tag = new PartesDoHexagono(forma, brilho, escala, deslocamento, 1);
            return grid;
        }

        private static Geometry GeometriaDoHexagono(double raio, double cx, double cy)
        {
            var figura = new PathFigure { IsClosed = true, IsFilled = true };
            for (var i = 0; i < 6; i++)
            {
                var angulo = Math.PI / 180 * (60 * i - 90); // ponta para cima
                var ponto = new Point(cx + raio * Math.Cos(angulo), cy + raio * Math.Sin(angulo));
                if (i == 0)
                    figura.StartPoint = ponto;
                else
                    figura.Segments.Add(new LineSegment(ponto, true));
            }
            var geometria = new PathGeometry(new[] { figura });
            geometria.Freeze();
            return geometria;
        }

        // ── Cartão de detalhe ──

        private Border CriarCartao()
        {
            return new Border
            {
                Background = TemaDaColmeia.Superficie,
                BorderBrush = TemaDaColmeia.BordaForte,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 10, 12, 10),
                Width = 240,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
                Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 4, Opacity = 0.35, Direction = 270 },
            };
        }

        private void MostrarDetalhe(CelulaDeEdicao celula, Hex hex)
        {
            var (tom, _) = TemaDaColmeia.DoDominio(celula.Dominio);
            var pilha = new StackPanel();
            pilha.Children.Add(new TextBlock
            {
                Text = celula.Titulo, Foreground = TemaDaColmeia.TextoForte, FontFamily = TemaDaColmeia.Fonte,
                FontSize = 13, FontWeight = FontWeights.Medium, TextWrapping = TextWrapping.Wrap,
            });
            pilha.Children.Add(new TextBlock
            {
                Text = celula.Detalhe, Foreground = TemaDaColmeia.Texto, FontFamily = TemaDaColmeia.Fonte,
                FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0),
            });
            // G16: o que falta na parede, na cor da próxima etapa pendente.
            if (EtapasDe(celula) is { } feitas)
            {
                var pendentes = TemaDaColmeia.Etapas.Where(e => !feitas.HasFlag(e.Etapa)).ToList();
                pilha.Children.Add(new TextBlock
                {
                    Text = pendentes.Count == 0 ? "Parede finalizada." : "Falta: " + string.Join(" → ", pendentes.Select(e => e.Nome)),
                    Foreground = pendentes.Count == 0 ? TemaDaColmeia.DestaqueTexto : pendentes[0].Tom,
                    FontFamily = TemaDaColmeia.Fonte, FontSize = 12, FontWeight = FontWeights.Medium,
                    TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0),
                });
            }
            var rodape = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            rodape.Children.Add(new Ellipse { Width = 6, Height = 6, Fill = tom, VerticalAlignment = VerticalAlignment.Center });
            rodape.Children.Add(new TextBlock
            {
                Text = celula.Rodape ?? (celula.DaCadeia ? $"{celula.Parede} · alcançada pela cadeia" : PermiteDesfazer ? $"{celula.Parede} · clique para desfazer" : $"{celula.Parede} · duplo clique abre a elevação"),
                TextWrapping = TextWrapping.Wrap, MaxWidth = 200,
                Foreground = TemaDaColmeia.TextoFraco, FontFamily = TemaDaColmeia.Fonte, FontSize = 11,
                Margin = new Thickness(6, 0, 0, 0),
            });
            pilha.Children.Add(rodape);
            _cartao.Child = pilha;

            // Fora da colmeia, do lado da célula, na altura dela: o cartão nunca cobre outras células.
            var (x, y) = hex.Centro(Raio);
            var xs = _grade.Ocupadas.Keys.Select(h => h.Centro(Raio).X).ToList();
            var meiaLargura = Math.Sqrt(3) * Raio / 2;
            var esquerda = x >= 0 ? xs.Max() + meiaLargura + 14 : xs.Min() - meiaLargura - 14 - _cartao.Width;
            Canvas.SetLeft(_cartao, esquerda);
            Canvas.SetTop(_cartao, y - Raio);

            // Entra deslizando 6 px a partir da colmeia.
            var surgir = new TranslateTransform(x >= 0 ? -6 : 6, 0);
            _cartao.RenderTransform = surgir;
            _cartao.Visibility = Visibility.Visible;
            Animar(surgir, TranslateTransform.XProperty, 0, 160, new QuadraticEase { EasingMode = EasingMode.EaseOut });
            _cartao.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));
        }

        private void EsconderDetalhe() => _cartao.Visibility = Visibility.Collapsed;

        // ── Contorno dos favos ──

        /// <summary>
        /// Linha no vão entre células onde o favo termina (vizinho livre, de outro favo ou do núcleo): cada parede/família
        /// aparece como um bloco contornado, mesmo encostada nas outras.
        /// </summary>
        private void DesenharContornos()
        {
            var geometria = new StreamGeometry();
            using (var ctx = geometria.Open())
            {
                foreach (var (celula, hex, _) in _celulas.Values)
                {
                    var (cx, cy) = hex.Centro(Raio);
                    foreach (var vizinho in hex.Vizinhos())
                    {
                        if (_grade.FavoDe(vizinho) == celula.Favo)
                            continue;
                        var (vx, vy) = vizinho.Centro(Raio);
                        var angulo = Math.Atan2(vy - cy, vx - cx);
                        const double meio = Math.PI / 6;
                        ctx.BeginFigure(new Point(cx + Raio * Math.Cos(angulo - meio), cy + Raio * Math.Sin(angulo - meio)), false, false);
                        ctx.LineTo(new Point(cx + Raio * Math.Cos(angulo + meio), cy + Raio * Math.Sin(angulo + meio)), true, true);
                    }
                }
            }
            geometria.Freeze();
            _contornos.Data = geometria;
        }

        // ── Layout ──

        private static void Posicionar(FrameworkElement visual, Hex hex)
        {
            var (x, y) = hex.Centro(Raio);
            Canvas.SetLeft(visual, x - Math.Sqrt(3) * Raio / 2);
            Canvas.SetTop(visual, y - Raio);
        }

        /// <summary>A janela cresce junto com a colmeia, mantendo o centro parado na tela.</summary>
        private void Reposicionar()
        {
            var pontos = _grade.Ocupadas.Keys.Select(h => h.Centro(Raio)).ToList();
            var largura = 2 * (pontos.Max(p => Math.Abs(p.X)) + Raio + MargemLateral);
            var altura = 2 * (pontos.Max(p => Math.Abs(p.Y)) + Raio + MargemVertical);

            if (largura > Width)
            {
                if (IsLoaded) Left -= (largura - Width) / 2;
                Width = largura;
            }
            if (altura > Height)
            {
                if (IsLoaded) Top -= (altura - Height) / 2;
                Height = altura;
            }
            _raiz.Width = Width;
            _raiz.Height = Height;
            Canvas.SetLeft(_mundo, Width / 2);
            Canvas.SetTop(_mundo, Height / 2);
        }

        /// <summary>Contador com pulinho quando sobe; OK e Cancelar esmaecem quando não há edição (continuam clicáveis).</summary>
        private void AtualizarContador(bool animar = true)
        {
            var anterior = int.TryParse(_contador.Text, out var n) ? n : 0;
            _contador.Text = (_soAvisos ? Alertas : Pendentes).ToString();
            if (animar && Pendentes > anterior)
                Pulsar(_hexDoContador, 1.1);
            var opacidade = Pendentes > 0 ? 1.0 : 0.5;
            Animar(_hexDoOk, OpacityProperty, opacidade, animar ? 200 : 0);
            Animar(_hexDoCancelar, OpacityProperty, opacidade, animar ? 200 : 0);
        }

        // ── Animações ──

        private static void Nascer(FrameworkElement visual)
        {
            var escala = Partes(visual).Escala;
            var duracao = TimeSpan.FromMilliseconds(320);
            var mola = new BackEase { Amplitude = 0.35, EasingMode = EasingMode.EaseOut };
            escala.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.2, 1, duracao) { EasingFunction = mola });
            escala.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.2, 1, duracao) { EasingFunction = mola });
            visual.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)));
        }

        /// <summary>Sobe até <paramref name="pico"/> e volta com mola (sem mexer no estado de hover).</summary>
        private static void Pulsar(FrameworkElement visual, double pico, double atrasoMs = 0)
        {
            var escala = Partes(visual).Escala;
            var atual = escala.ScaleX;
            var quadros = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(atrasoMs) };
            quadros.KeyFrames.Add(new EasingDoubleKeyFrame(atual * pico, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(90)),
                new QuadraticEase { EasingMode = EasingMode.EaseOut }));
            quadros.KeyFrames.Add(new EasingDoubleKeyFrame(atual, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(320)),
                new BackEase { Amplitude = 0.5, EasingMode = EasingMode.EaseOut }));
            escala.BeginAnimation(ScaleTransform.ScaleXProperty, quadros);
            escala.BeginAnimation(ScaleTransform.ScaleYProperty, quadros);
        }

        /// <summary>Contorno acende na <paramref name="cor"/> e volta ao normal.</summary>
        private static void Piscar(FrameworkElement visual, Color cor, TimeSpan atraso)
        {
            var forma = Partes(visual).Forma;
            var original = (forma.Stroke as SolidColorBrush)?.Color ?? cor;
            var pincel = new SolidColorBrush(original);
            forma.Stroke = pincel;
            var quadros = new ColorAnimationUsingKeyFrames { BeginTime = atraso };
            quadros.KeyFrames.Add(new LinearColorKeyFrame(cor, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(80))));
            quadros.KeyFrames.Add(new EasingColorKeyFrame(original, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(700)),
                new QuadraticEase { EasingMode = EasingMode.EaseIn }));
            pincel.BeginAnimation(SolidColorBrush.ColorProperty, quadros);

            var brilho = new DoubleAnimationUsingKeyFrames { BeginTime = atraso };
            brilho.KeyFrames.Add(new LinearDoubleKeyFrame(0.1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(80))));
            brilho.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(600))));
            Partes(visual).Brilho.BeginAnimation(OpacityProperty, brilho);
        }

        /// <summary>Encolhe até <paramref name="escalaFinal"/>, desliza (dx, dy), apaga e sai do Canvas.</summary>
        private void Sumir(FrameworkElement visual, TimeSpan atraso, double escalaFinal, double dx, double dy, TimeSpan duracao, IEasingFunction? suavizacao)
        {
            var partes = Partes(visual);
            visual.IsHitTestVisible = false;
            DoubleAnimation Para(double valor) => new(valor, duracao) { BeginTime = atraso, EasingFunction = suavizacao };
            var apagar = Para(0);
            apagar.Completed += (_, _) => _mundo.Children.Remove(visual);
            partes.Escala.BeginAnimation(ScaleTransform.ScaleXProperty, Para(escalaFinal));
            partes.Escala.BeginAnimation(ScaleTransform.ScaleYProperty, Para(escalaFinal));
            if (dx != 0 || dy != 0)
            {
                partes.Deslocamento.BeginAnimation(TranslateTransform.XProperty, Para(dx));
                partes.Deslocamento.BeginAnimation(TranslateTransform.YProperty, Para(dy));
            }
            visual.BeginAnimation(OpacityProperty, apagar);
        }

        private static void Animar(Animatable alvo, DependencyProperty propriedade, double valor, double ms, IEasingFunction? suavizacao = null)
        {
            if (ms <= 0)
            {
                alvo.BeginAnimation(propriedade, null);
                alvo.SetValue(propriedade, valor);
                return;
            }
            alvo.BeginAnimation(propriedade, new DoubleAnimation(valor, TimeSpan.FromMilliseconds(ms)) { EasingFunction = suavizacao });
        }

        private static void Animar(UIElement alvo, DependencyProperty propriedade, double valor, double ms)
        {
            if (ms <= 0)
            {
                alvo.BeginAnimation(propriedade, null);
                alvo.SetValue(propriedade, valor);
                return;
            }
            alvo.BeginAnimation(propriedade, new DoubleAnimation(valor, TimeSpan.FromMilliseconds(ms)));
        }

        private static TextBlock Texto(string texto, double tamanho, Brush cor, FontWeight? peso = null) => new()
        {
            Text = texto,
            FontFamily = TemaDaColmeia.Fonte,
            FontSize = tamanho,
            FontWeight = peso ?? FontWeights.Normal,
            Foreground = cor,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            // Cabe dentro do hexágono; nome maior (ex.: da elevação) termina em "…" e aparece inteiro no cartão.
            MaxWidth = Math.Sqrt(3) * Raio - 12,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };

        private static StackPanel Empilhar(params UIElement[] itens)
        {
            var pilha = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
            };
            foreach (var item in itens)
                pilha.Children.Add(item);
            return pilha;
        }
    }
}
