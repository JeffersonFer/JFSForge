using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using JFSForge.UI.Windows.Colmeia;

namespace PrototipoColmeia
{
    /// <summary>Sessão de exemplo: edição da família A (mestra PAR-01) cuja cadeia alcança a família B e paredes únicas.</summary>
    public static class Programa
    {
        private const string A = "Família A";
        private const string B = "Família B";
        private const string C = "Família C";
        private const string Unica = "PAR-09";
        private const EtapasFeitas Fe = EtapasFeitas.Fiadas, Co = EtapasFeitas.Completar, Cp = EtapasFeitas.Compatibilizar;

        private static readonly CelulaDeEdicao[] Sessao =
        {
            new("1", "1ª fiada", "Elevação PAR-01 Térreo", "1ª fiada refeita", "Replicada em PAR-04 e PAR-07 (PAR-07 espelhada).", DominioDaEdicao.Fiadas, A, Etapas: Fe, ChaveDaParede: "P01"),
            new("2", "2ª fiada", "PAR-01", "2ª fiada refeita", "Defasagem recalculada; replicada nos 2 membros.", DominioDaEdicao.Fiadas, A, ChaveDaParede: "P01"),
            new("3", "Nó L", "PAR-01", "Amarração invertida", "No nó com PAR-02 agora passa a PAR-01.", DominioDaEdicao.Fiadas, A, ChaveDaParede: "P01"),
            new("4", "1ª fiada", "PAR-02", "Reprocessada pela cadeia", "O nó com PAR-01 mudou. Replicada no membro PAR-05.", DominioDaEdicao.Fiadas, B, A, Etapas: Fe, ChaveDaParede: "P02"),
            new("5", "Ponta", "PAR-09", "Parede única reprocessada", "Vizinha de PAR-07 (membro espelhado da família A).", DominioDaEdicao.Fiadas, Unica, A, Etapas: Fe, ChaveDaParede: "P09"),
            new("6", "Completar", "PAR-01", "Fiadas completadas", "Até a laje, com a última fiada cortada a 11 cm.", DominioDaEdicao.Completar, A, Etapas: Fe | Co, ChaveDaParede: "P01"),
            new("7", "2ª fiada", "PAR-02", "Reprocessada pela cadeia", "Acompanhou a nova 1ª fiada.", DominioDaEdicao.Fiadas, B, A, ChaveDaParede: "P02"),
            new("8", "Compatib.", "PAR-01", "Blocos compatibilizados", "Janela J1 e porta P1.", DominioDaEdicao.Compatibilizar, A, Etapas: Fe | Co | Cp, ChaveDaParede: "P01"),
            new("9", "Armar", "PAR-01", "Parede armada", "Cinta a meia altura e verga da J1.", DominioDaEdicao.Armar, A, Etapas: EtapasFeitas.Todas, ChaveDaParede: "P01"),
            new("10", "1ª fiada", "PAR-11", "Reprocessada pela cadeia", "Vizinha de PAR-05 (membro da família B).", DominioDaEdicao.Fiadas, C, B, Etapas: Fe, ChaveDaParede: "P11"),
            new("11", "Bloco", "PAR-01", "Edição manual", "Bloco 39 trocado por 34 + 4 no Revit.", DominioDaEdicao.Manual, A, ChaveDaParede: "P01"),
            new("12", "Completar", "PAR-02", "Fiadas completadas", "A 2ª nova subiu até a laje.", DominioDaEdicao.Completar, B, A, Etapas: Fe | Co, ChaveDaParede: "P02"),
        };

        [STAThread]
        public static void Main(string[] args)
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            var icones = Array.IndexOf(args, "--icones");
            if (icones >= 0 && icones + 1 < args.Length)
            {
                IconesDoAgrupador.Gerar(args[icones + 1]);
                return;
            }
            var indicador = Array.IndexOf(args, "--indicador");
            if (indicador >= 0 && indicador + 1 < args.Length)
            {
                IndicadorDaColmeia.SalvarAmostra(args[indicador + 1]);
                return;
            }
            var indice = Array.IndexOf(args, "--png");
            if (indice >= 0 && indice + 1 < args.Length)
            {
                Renderizar(args[indice + 1], args.Contains("--estados"), args.Contains("--avisos"));
                return;
            }

            var janela = new JanelaDaColmeia { Topmost = true, WindowStartupLocation = WindowStartupLocation.CenterScreen };
            janela.Confirmou += () => janela.Concluir(aplicou: true);
            janela.Cancelou += () => janela.Concluir(aplicou: false);
            janela.Saiu += janela.Close;
            janela.DesfazerPedido += c => janela.Remover(c.Id);

            var proxima = 0;
            var relogio = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
            relogio.Tick += (_, _) =>
            {
                if (proxima >= Sessao.Length) { relogio.Stop(); return; }
                janela.Adicionar(Sessao[proxima++]);
            };
            janela.Loaded += (_, _) => relogio.Start();
            app.Run(janela);
        }

        /// <summary>Colmeia completa, com o cartão de uma edição da cadeia aberto, sobre um fundo claro (vista do Revit).</summary>
        private static void Renderizar(string caminho, bool estados, bool avisos = false)
        {
            var janela = new JanelaDaColmeia();
            if (avisos)
            {
                janela.ModoSoAvisos("agrupador desligado");
                janela.Adicionar(new CelulaDeEdicao("aviso-1", "Completar", "Elevação PAR-03 Térreo", "Não autocompletou", "Laje entrando a 268 cm — complete à mão para decidir cortar ou nascer.", DominioDaEdicao.Alerta, "avisos", Rodape: "Elevação PAR-03 Térreo · duplo clique abre a elevação"), animar: false);
                janela.Adicionar(new CelulaDeEdicao("aviso-2", "Completar", "Elevação PAR-09 Térreo", "Não autocompletou", "As fiadas não batem a altura da parede (282 cm).", DominioDaEdicao.Alerta, "avisos", Rodape: "Elevação PAR-09 Térreo · duplo clique abre a elevação"), animar: false);
                janela.MostrarDetalhe("aviso-1");
                goto renderizar;
            }
            foreach (var celula in Sessao)
                janela.Adicionar(celula, animar: false);
            janela.MostrarDetalhe(estados ? "3" : "12");
            if (estados)
            {
                janela.SimularEstado("3", EstadoDoHexagono.Hover);       // acende o favo da família A
                janela.SimularEstado("10", EstadoDoHexagono.Pressionado);
            }

            renderizar:
            var conteudo = (FrameworkElement)janela.Content;
            janela.Content = null;
            var largura = janela.Width;
            var altura = janela.Height;
            var moldura = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0xF3, 0xF3, 0xF3)),
                Width = largura,
                Height = altura,
                Child = conteudo,
            };
            moldura.Measure(new Size(largura, altura));
            moldura.Arrange(new Rect(0, 0, largura, altura));
            moldura.UpdateLayout();

            var bitmap = new RenderTargetBitmap((int)(largura * 1.5), (int)(altura * 1.5), 144, 144, PixelFormats.Pbgra32);
            bitmap.Render(moldura);
            var codificador = new PngBitmapEncoder();
            codificador.Frames.Add(BitmapFrame.Create(bitmap));
            using var arquivo = File.Create(caminho);
            codificador.Save(arquivo);
        }
    }
}
