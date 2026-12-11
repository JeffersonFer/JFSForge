using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using FormaHex = System.Windows.Shapes.Path;

namespace JFSForge.UI.Windows.Colmeia
{
    /// <summary>O que o indicador está dizendo.</summary>
    public enum ModoDoIndicador
    {
        /// <summary>OK: luz teal rápida, sentido horário, com progresso.</summary>
        Aplicando,
        /// <summary>Cancelar: a mesma luz em vermelho, sentido anti-horário.</summary>
        Desfazendo,
        /// <summary>Clique esperando o Revit (comando ativo): pulso cinza lento passeando pelos hexágonos.</summary>
        Ocupado,
    }

    /// <summary>
    /// Feedback de processamento da colmeia. A colmeia vive na thread do Revit e congela junto com ele durante o OK; por
    /// isso o indicador é uma janelinha transparente <b>na própria thread</b>, desenhada por cima do núcleo: a luz continua
    /// correndo e o progresso chega por BeginInvoke mesmo com o Revit ocupado. Enquanto aparece, ela também segura os
    /// cliques no núcleo (nada de OK duplo). Respeita "menos animação" do Windows (luz parada, só o texto muda).
    /// Todos os métodos podem ser chamados de qualquer thread.
    /// </summary>
    public sealed class IndicadorDaColmeia : IDisposable
    {
        private const double Raio = JanelaDaColmeia.RaioDoHex;
        private const double Folga = JanelaDaColmeia.FolgaDoHex;
        private const double Largura = 460;
        private const double Altura = 330;
        private const double DeslocamentoDoNucleo = 30; // núcleo acima do meio: a faixa de texto fica embaixo do anel

        // Vizinhos do núcleo em sentido horário na tela (y para baixo), começando à direita.
        private static readonly Hex[] Anel = { new(1, 0), new(0, 1), new(-1, 1), new(-1, 0), new(0, -1), new(1, -1) };

        private readonly Dispatcher _dispatcher;
        private Window _janela = null!;
        private readonly FormaHex[] _luzes = new FormaHex[6];
        private TextBlock _contador = null!;
        private TextBlock _legenda = null!;
        private TextBlock _linha = null!;
        private Border _faixa = null!;
        private ModoDoIndicador? _modo;
        private DateTime _inicio;
        private bool _animando;

        public IndicadorDaColmeia()
        {
            Dispatcher? dispatcher = null;
            using var pronto = new ManualResetEventSlim();
            var thread = new Thread(() =>
            {
                dispatcher = Dispatcher.CurrentDispatcher;
                Montar();
                pronto.Set();
                Dispatcher.Run();
            })
            {
                IsBackground = true,
                Name = "JFS Forge · indicador da colmeia",
            };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            pronto.Wait();
            _dispatcher = dispatcher!;
        }

        private IndicadorDaColmeia(bool semThread)
        {
            _dispatcher = Dispatcher.CurrentDispatcher;
            Montar();
        }

        /// <summary>Protótipo/documentação: os três estados lado a lado num PNG (quadro congelado de cada animação).</summary>
        public static void SalvarAmostra(string caminho)
        {
            var linha = new StackPanel { Orientation = Orientation.Horizontal, Background = Solido("#14151A") };
            foreach (var (modo, segundos, contador, texto) in new[]
            {
                (ModoDoIndicador.Aplicando, 0.3, "3/7", "Replicando · grupo Grupo 3 a partir de PAR-07"),
                (ModoDoIndicador.Desfazendo, 0.3, "…", "Desfazendo a rodada…"),
                (ModoDoIndicador.Ocupado, 1.0, "…", "Revit ocupado · tecle Esc para terminar o comando"),
            })
            {
                var amostra = new IndicadorDaColmeia(semThread: true) { _modo = modo, _inicio = DateTime.UtcNow.AddSeconds(-segundos) };
                amostra._contador.Text = contador;
                amostra._legenda.Text = modo == ModoDoIndicador.Aplicando ? "aplicando" : modo == ModoDoIndicador.Desfazendo ? "desfazendo" : "aguardando";
                amostra.MostrarLinha(texto);
                amostra.Quadro(null, EventArgs.Empty);
                var conteudo = (UIElement)amostra._janela.Content;
                amostra._janela.Content = null;
                linha.Children.Add(conteudo);
            }
            linha.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            linha.Arrange(new Rect(linha.DesiredSize));
            linha.UpdateLayout();
            var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(
                (int)(linha.ActualWidth * 1.5), (int)(linha.ActualHeight * 1.5), 144, 144, PixelFormats.Pbgra32);
            bitmap.Render(linha);
            var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
            png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
            using var arquivo = System.IO.File.Create(caminho);
            png.Save(arquivo);
        }

        /// <summary>Mostra o indicador centrado em <paramref name="centroNaTela"/> (centro do contador, em DIPs).</summary>
        public void Mostrar(ModoDoIndicador modo, Point centroNaTela, string? contador = null, string? linha = null) =>
            _dispatcher.BeginInvoke(() =>
            {
                _janela.Left = centroNaTela.X - Largura / 2;
                _janela.Top = centroNaTela.Y - (Altura / 2 - DeslocamentoDoNucleo);
                if (_modo != modo)
                    _inicio = DateTime.UtcNow;
                _modo = modo;
                _contador.Text = contador ?? "…";
                _legenda.Text = modo switch
                {
                    ModoDoIndicador.Aplicando => "aplicando",
                    ModoDoIndicador.Desfazendo => "desfazendo",
                    _ => "aguardando",
                };
                MostrarLinha(linha ?? modo switch
                {
                    ModoDoIndicador.Desfazendo => "Desfazendo a rodada…",
                    ModoDoIndicador.Ocupado => "Revit ocupado · tecle Esc para terminar o comando",
                    _ => "Replicando…",
                });
                if (!_janela.IsVisible)
                    _janela.Show();
                Animar(true);
            });

        /// <summary>Progresso: "3/7" e "Replicando · PAR-07".</summary>
        public void Atualizar(string? contador, string? linha) =>
            _dispatcher.BeginInvoke(() =>
            {
                if (contador != null)
                    _contador.Text = contador;
                if (linha != null)
                    MostrarLinha(linha);
            });

        public void Esconder() =>
            _dispatcher.BeginInvoke(() =>
            {
                _modo = null;
                Animar(false);
                _janela.Hide();
            });

        public void Dispose()
        {
            if (_dispatcher.HasShutdownStarted)
                return;
            _dispatcher.BeginInvoke(() =>
            {
                Animar(false);
                _janela.Close();
                _dispatcher.BeginInvokeShutdown(DispatcherPriority.Normal);
            });
        }

        // ── Montagem (na thread do indicador) ──

        private void Montar()
        {
            var raiz = new Canvas { Width = Largura, Height = Altura, Background = null };
            var (cx, cy) = (Largura / 2, Altura / 2 - DeslocamentoDoNucleo);

            for (var i = 0; i < Anel.Length; i++)
            {
                var (x, y) = Anel[i].Centro(Raio);
                // Fill quase transparente: some aos olhos mas pega o clique (nada de OK duplo durante o processamento).
                _luzes[i] = new FormaHex
                {
                    Data = Hexagono(cx + x, cy + y),
                    Fill = Solido("#01000000"),
                    StrokeThickness = 2.5,
                    Stroke = Solido("#13E8AF"),
                    StrokeLineJoin = PenLineJoin.Round,
                };
                raiz.Children.Add(_luzes[i]);
            }

            raiz.Children.Add(new FormaHex
            {
                Data = Hexagono(cx, cy),
                Fill = Solido("#22232B"),
                Stroke = Solido("#3A3D49"),
                StrokeThickness = 1,
            });
            _contador = Texto(20, "#F2F3F5", FontWeights.Medium);
            _legenda = Texto(11, "#868D9B", FontWeights.Normal);
            var pilha = new StackPanel { Width = Math.Sqrt(3) * Raio, Children = { _contador, _legenda } };
            pilha.Loaded += (_, _) =>
            {
                Canvas.SetLeft(pilha, cx - pilha.ActualWidth / 2);
                Canvas.SetTop(pilha, cy - pilha.ActualHeight / 2);
            };
            pilha.SizeChanged += (_, _) => Canvas.SetTop(pilha, cy - pilha.ActualHeight / 2);
            Canvas.SetLeft(pilha, cx - Math.Sqrt(3) * Raio / 2);
            Canvas.SetTop(pilha, cy - 20);
            raiz.Children.Add(pilha);

            _linha = Texto(12, "#C9CED8", FontWeights.Normal);
            _faixa = new Border
            {
                Background = Solido("#22232B"),
                BorderBrush = Solido("#3A3D49"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 4, 10, 5),
                Child = _linha,
            };
            _faixa.SizeChanged += (_, _) => Canvas.SetLeft(_faixa, (Largura - _faixa.ActualWidth) / 2);
            Canvas.SetTop(_faixa, cy + 2 * Raio * 1.5 + 6);
            raiz.Children.Add(_faixa);

            _janela = new Window
            {
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false,
                ShowActivated = false,
                Topmost = true, // sem Owner de propósito: dono em outra thread prenderia a fila de entrada à do Revit
                Width = Largura,
                Height = Altura,
                Content = raiz,
                Title = "JFS Forge · processando",
            };
        }

        private void MostrarLinha(string texto)
        {
            _linha.Text = texto;
            _faixa.Visibility = string.IsNullOrEmpty(texto) ? Visibility.Collapsed : Visibility.Visible;
        }

        // ── Animação (CompositionTarget, na thread do indicador) ──

        private void Animar(bool ligar)
        {
            if (ligar == _animando)
                return;
            _animando = ligar;
            if (ligar)
                CompositionTarget.Rendering += Quadro;
            else
                CompositionTarget.Rendering -= Quadro;
        }

        private void Quadro(object? sender, EventArgs e)
        {
            if (_modo is not { } modo)
                return;
            var t = (DateTime.UtcNow - _inicio).TotalSeconds;
            var movimento = SystemParameters.ClientAreaAnimation;

            if (modo == ModoDoIndicador.Ocupado)
            {
                // Pulso lento (uma volta em ~5 s) que acende e apaga suave em cada hexágono, respirando de leve.
                var posicao = movimento ? t * 1.2 % 6 : 0;
                var respira = movimento ? 0.75 + 0.25 * Math.Sin(t * 2.4) : 1;
                for (var i = 0; i < 6; i++)
                {
                    var d = Math.Abs(posicao - i);
                    d = Math.Min(d, 6 - d);
                    var a = Math.Cos(Math.Min(d, 1.6) / 1.6 * Math.PI / 2);
                    Pintar(i, "#868D9B", 0.75 * a * respira, 0.12 * a * respira);
                }
                return;
            }

            // Aplicando (horário, teal) / Desfazendo (anti-horário, vermelho): luz rápida com rastro de 2.
            var cor = modo == ModoDoIndicador.Aplicando ? "#13E8AF" : "#FB8A8A";
            var sentido = modo == ModoDoIndicador.Aplicando ? 1 : -1;
            var cabeca = movimento ? (int)Math.Floor(t * 8) : 0;
            for (var i = 0; i < 6; i++)
            {
                var d = ((cabeca - i * sentido) % 6 + 6) % 6;
                Pintar(i, cor, d switch { 0 => 0.95, 1 => 0.45, 2 => 0.15, _ => 0 }, 0);
            }
        }

        private void Pintar(int i, string cor, double contorno, double preenchimento)
        {
            var luz = _luzes[i];
            luz.Stroke = Solido(cor, contorno);
            luz.Fill = preenchimento > 0.004 ? Solido(cor, preenchimento) : Solido("#01000000");
        }

        // ── Utilitários ──

        private static Geometry Hexagono(double cx, double cy)
        {
            var r = Raio - Folga;
            var figura = new PathFigure { IsClosed = true, IsFilled = true };
            for (var i = 0; i < 6; i++)
            {
                var angulo = Math.PI / 180 * (60 * i - 90); // ponta para cima, como a colmeia
                var ponto = new Point(cx + r * Math.Cos(angulo), cy + r * Math.Sin(angulo));
                if (i == 0)
                    figura.StartPoint = ponto;
                else
                    figura.Segments.Add(new LineSegment(ponto, true));
            }
            var geometria = new PathGeometry(new[] { figura });
            geometria.Freeze();
            return geometria;
        }

        private static TextBlock Texto(double tamanho, string cor, FontWeight peso) => new()
        {
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = tamanho,
            FontWeight = peso,
            Foreground = Solido(cor),
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center,
        };

        private static SolidColorBrush Solido(string hex, double opacidade = 1)
        {
            var pincel = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)) { Opacity = opacidade };
            pincel.Freeze();
            return pincel;
        }
    }
}
