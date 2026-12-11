using System.Diagnostics;
using System.IO;
using System.Reflection;
using JFSForge.Core.Seguranca;

namespace JFSForge.Revit.Application.Seguranca;

/// <summary>
/// Dispara o ajudante de auto-desinstalação quando o período de teste expirou por DATA (Camada 0)
/// e não há licença válida. Nunca dispara por suspeita de fraude (relógio atrasado etc.) — a decisão
/// usa <see cref="DecisorDeRemocao"/>, que olha só a data fixa, nunca o <c>EstaValido()</c> cheio.
///
/// O ajudante (<c>JFSForgeDesinstalador.exe</c>) é um exe independente, assinado na entrega, instalado
/// em <c>%ProgramData%\JFSForge\Desinstalador</c>. Ele se copia para o %TEMP% e roda de lá, então
/// consegue apagar a própria árvore de instalação. Aqui só o localizamos e o lançamos destacado.
///
/// Chamado pelo <see cref="PortaoDeSeguranca"/>: no fechamento do Revit (última sessão roda normal, aí dispara) e
/// como rede quando a abertura é bloqueada (caso um crash tenha impedido o disparo anterior). Só roda com o
/// interruptor <c>FimDeTeste</c> ligado (<c>build/Seguranca.props</c>) — inerte no Debug. Nunca lança.
/// </summary>
internal static class GuardiaoDeFimDeTeste
{
    private const string NomeDoAjudante = "JFSForgeDesinstalador.exe";

    public static void DispararSeExpirado(bool licencaAutoriza)
    {
        try
        {
            if (!DecisorDeRemocao.DeveRemover(DateTime.Now, ControleExpiracao.DataExpiracao, licencaAutoriza))
                return;

            // Um só disparo por máquina, mesmo com vários Revit abrindo/fechando ao mesmo tempo.
            using var trava = new Mutex(initiallyOwned: true, @"Global\JFSForgeFimDeTeste", out var souOPrimeiro);
            if (!souOPrimeiro)
                return;

            var ajudante = LocalizarAjudante();
            if (ajudante is null)
                return;

            Process.Start(new ProcessStartInfo(ajudante)
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(ajudante)!,
            });
        }
        catch
        {
            // Limpeza best-effort: a trava de verdade é a Camada 0, que já bloqueou o plugin na data.
        }
    }

    /// <summary>
    /// Procura o exe relativo à DLL do plugin (<c>…\JFSForge\DLLs\{ano}</c>):
    /// primeiro <c>…\JFSForge\Desinstalador\</c>, depois ao lado da própria DLL (fallback).
    /// </summary>
    private static string? LocalizarAjudante()
    {
        var dllDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        if (string.IsNullOrEmpty(dllDir))
            return null;

        var candidatos = new[]
        {
            Path.GetFullPath(Path.Combine(dllDir, "..", "..", "Desinstalador", NomeDoAjudante)),
            Path.Combine(dllDir, NomeDoAjudante),
        };

        return candidatos.FirstOrDefault(File.Exists);
    }
}
