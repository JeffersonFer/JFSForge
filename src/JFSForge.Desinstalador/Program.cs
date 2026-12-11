using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using JFSForge.Core.Seguranca;

namespace JFSForge.Desinstalador;

/// <summary>
/// Ajudante de fim-de-teste do JFS Forge. Dois modos:
///
///  - Normal (como o plugin o chama): o exe está dentro da árvore que será apagada
///    (<c>%ProgramData%\JFSForge\Desinstalador</c>). Não dá para apagar essa árvore com ele rodando
///    de lá, então ele COPIA a própria pasta para <c>%TEMP%</c> e relança a cópia com <c>--interno</c>,
///    depois sai. Assim o trabalho roda de FORA da árvore.
///
///  - Interno (<c>--interno</c>, a cópia no %TEMP%): mostra a janela "Removendo…", apaga os <c>.addin</c>,
///    espera todas as instâncias do Revit fecharem, apaga as DLLs e a pasta do plugin, e por fim
///    agenda a auto-remoção da própria pasta temporária.
///
/// Sem UAC: apaga o que o usuário puder apagar; o que exigir admin (ex.: o <c>.addin</c> 2027 em
/// Program Files, arquivos de dono-admin) vai para a fila de exclusão no próximo reboot via
/// <c>MoveFileEx</c> — que também só efetiva com privilégio; se não houver, fica como resíduo
/// inofensivo (a Camada 0 já bloqueia o plugin na data; isto é só limpeza).
/// </summary>
internal static class Program
{
    private const int MOVEFILE_DELAY_UNTIL_REBOOT = 0x4;
    private static readonly int[] AnosRevit = { 2025, 2026, 2027 };

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool MoveFileEx(string lpExistingFileName, string? lpNewFileName, int dwFlags);

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (Contem(args, "--interno"))
                return RodarInterno(Valor(args, "--origem"));

            return Relancar();
        }
        catch
        {
            // Nunca propaga: um ajudante que estoura não pode virar um erro visível no shutdown do Revit.
            return 0;
        }
    }

    // --- Modo normal: copia a própria pasta para o %TEMP% e relança de lá ---------------------------

    private static int Relancar()
    {
        var origem = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
        var destino = Path.Combine(Path.GetTempPath(), "JFSForgeDesinst_" + Guid.NewGuid().ToString("N"));
        CopiarPasta(origem, destino);

        var exe = Path.Combine(destino, Path.GetFileName(Environment.ProcessPath) ?? "JFSForgeDesinstalador.exe");
        Process.Start(new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            WorkingDirectory = destino,
            ArgumentList = { "--interno", "--origem", origem },
        });
        return 0;
    }

    // --- Modo interno: a remoção de verdade, rodando do %TEMP% --------------------------------------

    private static int RodarInterno(string? origem)
    {
        var app = new System.Windows.Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var janela = new JanelaRemocao();
        app.MainWindow = janela;
        janela.Show();

        var trabalho = new Thread(() =>
        {
            try { Remover(origem, janela); }
            finally { janela.Dispatcher.Invoke(janela.Concluir); }
        })
        { IsBackground = true, Name = "RemocaoFimDeTeste" };

        janela.Fechada += () => app.Shutdown();
        trabalho.Start();
        app.Run();
        return 0;
    }

    private static void Remover(string? origem, JanelaRemocao janela)
    {
        var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var plano = PlanoDeDesinstalacao.Construir(programData, programFiles, AnosRevit);

        // 1) Os .addin primeiro: o plugin para de carregar no próximo arranque, mesmo que o resto falhe.
        foreach (var alvo in plano.Where(a => !a.EhDiretorio))
            ApagarArquivo(alvo.Caminho);

        // 2) Espera todas as instâncias do Revit fecharem (as DLLs ficam travadas enquanto houver uma).
        janela.Dispatcher.Invoke(() => janela.Status("Aguardando o Revit fechar para concluir a remoção…"));
        EsperarRevitFechar(TimeSpan.FromHours(2));

        janela.Dispatcher.Invoke(() => janela.Status("Removendo os componentes do JFS Forge…"));

        // 3) As DLLs por ano e a pasta raiz (que também contém esta pasta de origem).
        foreach (var alvo in plano.Where(a => a.EhDiretorio))
            ApagarDiretorio(alvo.Caminho);

        // 4) Garante a pasta de origem do ajudante (caso um dia fique fora da raiz).
        if (!string.IsNullOrWhiteSpace(origem))
            ApagarDiretorio(origem);

        // 5) A pasta temporária (onde este exe está rodando) só pode sumir depois que o processo sair.
        AgendarAutoRemocaoDaPastaTemporaria();
    }

    private static void EsperarRevitFechar(TimeSpan limite)
    {
        var relogio = Stopwatch.StartNew();
        while (relogio.Elapsed < limite && HaRevitAberto())
            Thread.Sleep(2000);
    }

    private static bool HaRevitAberto()
    {
        try
        {
            return Process.GetProcesses().Any(p =>
            {
                try { return ProcessosRevit.EhRevit(p.ProcessName); }
                catch { return false; }
            });
        }
        catch { return false; }
    }

    // --- Apagar (com fila de reboot como última rede) -----------------------------------------------

    private static void ApagarArquivo(string caminho)
    {
        try
        {
            if (!File.Exists(caminho))
                return;
            File.SetAttributes(caminho, FileAttributes.Normal);
            File.Delete(caminho);
        }
        catch
        {
            FilaDeReboot(caminho);
        }
    }

    private static void ApagarDiretorio(string caminho)
    {
        try
        {
            if (!Directory.Exists(caminho))
                return;
            Directory.Delete(caminho, recursive: true);
        }
        catch
        {
            // Apaga arquivo a arquivo o que der; o que estiver travado/sem permissão vai para o reboot.
            ApagarConteudoBestEffort(caminho);
            FilaDeReboot(caminho);
        }
    }

    private static void ApagarConteudoBestEffort(string diretorio)
    {
        try
        {
            foreach (var arquivo in Directory.EnumerateFiles(diretorio, "*", SearchOption.AllDirectories))
                ApagarArquivo(arquivo);
        }
        catch { /* best-effort */ }
    }

    /// <summary>Fila de exclusão no próximo reboot. Só efetiva com privilégio; sem ele, no-op silencioso.</summary>
    private static void FilaDeReboot(string caminho)
    {
        try { MoveFileEx(caminho, null, MOVEFILE_DELAY_UNTIL_REBOOT); }
        catch { /* sem privilégio: resíduo inofensivo */ }
    }

    private static void AgendarAutoRemocaoDaPastaTemporaria()
    {
        try
        {
            var pasta = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            // Espera este processo sair e então apaga a pasta temporária. %TEMP% é gravável pelo usuário.
            Process.Start(new ProcessStartInfo("cmd.exe")
            {
                Arguments = $"/c ping 127.0.0.1 -n 3 >nul & rmdir /s /q \"{pasta}\"",
                CreateNoWindow = true,
                UseShellExecute = false,
                WorkingDirectory = Environment.SystemDirectory,
            });
        }
        catch { /* resíduo em %TEMP%, limpo pelo Windows depois */ }
    }

    // --- Cópia de pasta ------------------------------------------------------------------------------

    private static void CopiarPasta(string origem, string destino)
    {
        Directory.CreateDirectory(destino);
        foreach (var dir in Directory.GetDirectories(origem, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(dir.Replace(origem, destino));
        foreach (var arquivo in Directory.GetFiles(origem, "*", SearchOption.AllDirectories))
            File.Copy(arquivo, arquivo.Replace(origem, destino), overwrite: true);
    }

    // --- args simples --------------------------------------------------------------------------------

    private static bool Contem(string[] args, string chave) =>
        Array.Exists(args, a => string.Equals(a, chave, StringComparison.OrdinalIgnoreCase));

    private static string? Valor(string[] args, string chave)
    {
        var i = Array.FindIndex(args, a => string.Equals(a, chave, StringComparison.OrdinalIgnoreCase));
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}

/// <summary>
/// Janela WPF (só por código) informativa do fim-de-teste. Não dá para fechá-la enquanto a remoção
/// corre; ao terminar, mostra "concluído" e habilita o OK (que é só reflexo — a remoção já aconteceu).
/// </summary>
internal sealed class JanelaRemocao : Window
{
    private readonly TextBlock _texto;
    private readonly Button _ok;
    private bool _concluido;

    public event Action? Fechada;

    public JanelaRemocao()
    {
        Title = "JFS Forge";
        Width = 460;
        Height = 190;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        ShowInTaskbar = true;

        _texto = new TextBlock
        {
            Text = "O período de teste do JFS Forge terminou.\nRemovendo os componentes do seu computador…",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(20, 20, 20, 10),
        };

        _ok = new Button
        {
            Content = "OK",
            Width = 90,
            Height = 28,
            IsEnabled = false,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(20, 0, 20, 20),
        };
        _ok.Click += (_, _) => Close();

        var painel = new DockPanel();
        DockPanel.SetDock(_ok, Dock.Bottom);
        painel.Children.Add(_ok);
        painel.Children.Add(_texto);
        Content = painel;

        Closing += (_, e) =>
        {
            if (!_concluido)
                e.Cancel = true; // não deixa fechar durante a remoção
        };
        Closed += (_, _) => Fechada?.Invoke();
    }

    public void Status(string texto) => _texto.Text = texto;

    public void Concluir()
    {
        _concluido = true;
        _texto.Text = "O período de teste do JFS Forge terminou.\nOs componentes foram removidos.";
        _ok.IsEnabled = true;
    }
}
