using System.Diagnostics;
using System.IO;
using System.Reflection;
using JFSForge.Core.Seguranca;

namespace JFSForge.Revit.Application.Seguranca;

/// <summary>
/// Log local de bloqueios: <c>%ProgramData%\JFSForge\diagnostico.log</c>. Uma linha por bloqueio, com o código de
/// suporte, o motivo e o detalhe técnico (ex.: qual cópia faltou, as datas do relógio). Só grava quando a política
/// tem o diagnóstico ligado e só quando BLOQUEIA (sessão liberada não escreve nada). Tamanho limitado (rotaciona
/// para <c>.1</c>). Nunca lança.
/// </summary>
internal static class DiagnosticoDeSeguranca
{
    private const long TamanhoMaximoBytes = 64 * 1024;

    public static readonly string Caminho = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "JFSForge", "diagnostico.log");

    public static void Registrar(Veredito veredito)
    {
        if (!PoliticaAtual.Valor.Diagnostico || veredito.Liberado)
            return;

        try
        {
            var pasta = Path.GetDirectoryName(Caminho)!;
            Directory.CreateDirectory(pasta);
            Rotacionar();

            var linha = string.Join(" | ",
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss zzz"),
                CodigoDeSuporte.De(veredito.Motivo),
                veredito.Motivo.ToString(),
                veredito.Detalhe ?? "-",
                "plugin " + (Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "?"),
                "pasta " + Path.GetFileName(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? "?"),
                "processo " + Process.GetCurrentProcess().ProcessName);

            File.AppendAllText(Caminho, linha + Environment.NewLine);
        }
        catch
        {
            // diagnóstico é best-effort: nunca atrapalha o plugin
        }
    }

    private static void Rotacionar()
    {
        var info = new FileInfo(Caminho);
        if (!info.Exists || info.Length < TamanhoMaximoBytes)
            return;

        var antigo = Caminho + ".1";
        if (File.Exists(antigo))
            File.Delete(antigo);
        File.Move(Caminho, antigo);
    }
}
