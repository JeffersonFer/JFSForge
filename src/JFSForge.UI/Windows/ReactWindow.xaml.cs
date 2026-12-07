using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Web.WebView2.Core;

namespace JFSForge.UI.Windows;

public partial class ReactWindow : Window
{
    public event Action<string>? MensagemRecebida;

    private readonly IntPtr _donoHandle;

    /// <param name="donoHandle">Handle da janela principal do Revit: dono da janela, para ela ficar sempre à frente do Revit
    /// e, no modo modal (ShowDialog), bloquear o ribbon — assim o botão não abre uma segunda janela.</param>
    public ReactWindow(string paginaHtml = "index.html", double largura = 800, double altura = 450, bool tamanhoFixo = true, IntPtr donoHandle = default)
    {
        InitializeComponent();

        Width = largura;
        Height = altura;

        if (tamanhoFixo)
        {
            ResizeMode = ResizeMode.NoResize;
        }

        _donoHandle = donoHandle;
        if (donoHandle != IntPtr.Zero)
            new WindowInteropHelper(this).Owner = donoHandle;

        // Abre no meio da janela do Revit (com o dono por handle, o WPF não sabe centralizar sozinho).
        SourceInitialized += (s, e) => CentralizarNoRevit();

        Loaded += async (s, e) => await CarregarPaginaComSeguranca(paginaHtml);
    }

    private async Task CarregarPaginaComSeguranca(string paginaHtml)
    {
        try
        {
            await CarregarPagina(paginaHtml);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Não foi possível carregar a interface:\n{ex.Message}",
                "JFS Forge",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            Close();
        }
    }

    private async Task CarregarPagina(string paginaHtml)
    {
        var pastaDeDados = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "JFSForge", "WebView2");

        var ambiente = await CoreWebView2Environment.CreateAsync(null, pastaDeDados);
        await WebView.EnsureCoreWebView2Async(ambiente);

        var assemblyFolder = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        var pastaBase = Path.Combine(assemblyFolder!, "WebUI");

        WebView.CoreWebView2.SetVirtualHostNameToFolderMapping(
            "appassets",
            pastaBase,
            CoreWebView2HostResourceAccessKind.Allow);

        WebView.CoreWebView2.WebMessageReceived += (s, e) =>
        {
            try
            {
                MensagemRecebida?.Invoke(e.WebMessageAsJson);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Erro ao processar a mensagem da interface:\n{ex.Message}",
                    "JFS Forge",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        };

        WebView.CoreWebView2.Navigate($"https://appassets/{paginaHtml}");
    }

    /// <summary>
    /// Janela já aberta e o botão do ribbon foi clicado de novo: volta a mostrar (mesmo minimizada ou escondida) e
    /// traz para frente, em vez de abrir uma segunda. Fica onde o usuário a deixou: só a primeira abertura centraliza.
    /// </summary>
    public void TrazerParaFrente()
    {
        if (!IsVisible)
            Show();
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
        Activate();
    }

    /// <summary>Põe a janela no meio da janela do Revit ao abrir (sem dono, ou maximizada, fica onde está).</summary>
    private void CentralizarNoRevit()
    {
        if (_donoHandle == IntPtr.Zero || WindowState != WindowState.Normal || !GetWindowRect(_donoHandle, out var dono))
            return;

        // GetWindowRect dá pixels do monitor; Left/Top são em unidades do WPF (1/96 pol.).
        var paraWpf = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice;
        if (paraWpf == null)
            return;

        var cantoSuperior = paraWpf.Value.Transform(new Point(dono.Esquerda, dono.Topo));
        var cantoInferior = paraWpf.Value.Transform(new Point(dono.Direita, dono.Baixo));
        var largura = ActualWidth > 0 ? ActualWidth : Width;
        var altura = ActualHeight > 0 ? ActualHeight : Height;

        Left = (cantoSuperior.X + cantoInferior.X - largura) / 2;
        Top = Math.Max(cantoSuperior.Y, (cantoSuperior.Y + cantoInferior.Y - altura) / 2);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RetanguloWin32
    {
        public int Esquerda, Topo, Direita, Baixo;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr janela, out RetanguloWin32 retangulo);

    public void EnviarMensagemParaReact(object mensagem)
    {
        try
        {
            var json = System.Text.Json.JsonSerializer.Serialize(mensagem);
            WebView.CoreWebView2?.PostWebMessageAsJson(json);
        }
        catch (Exception)
        {
            // Janela já fechada ou WebView descartado: não há para quem enviar.
        }
    }
}


//WebView.CoreWebView2.OpenDevToolsWindow(); // Debug