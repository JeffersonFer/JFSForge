using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using JFSForge.Core.Seguranca;

namespace JFSForge.Revit.Application.Seguranca
{
    /// <summary>
    /// Camada 3 — coleta os componentes da impressão da máquina (lado Revit/OS) e delega o hash ao
    /// Core (<see cref="ImpressaoDaMaquina"/>). Componentes, na ordem fixa:
    ///   1) MachineGuid (HKLM\SOFTWARE\Microsoft\Cryptography) — estável, sobrevive a reinstalar o app;
    ///   2) serial do volume do drive do sistema — estável até reformatar.
    /// MAC fica de fora por ora (instável: múltiplas NICs/VPN mudam). Um componente que não lê vira
    /// vazio e é ignorado pelo Core; se nada ler, a impressão é vazia (não amarra à máquina).
    /// </summary>
    internal static class ColetorDeImpressao
    {
        public static string Obter() => ImpressaoDaMaquina.Calcular(LerMachineGuid(), LerSerialDoVolume());

        private static string LerMachineGuid()
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
                using var chave = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography", writable: false);
                return chave?.GetValue("MachineGuid") as string ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string LerSerialDoVolume()
        {
            try
            {
                var raiz = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.System));
                if (string.IsNullOrEmpty(raiz))
                    return string.Empty;

                return GetVolumeInformation(raiz, null, 0, out var serial, out _, out _, null, 0)
                    ? serial.ToString("X8")
                    : string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetVolumeInformation(
            string rootPathName,
            StringBuilder? volumeNameBuffer,
            int volumeNameSize,
            out uint volumeSerialNumber,
            out uint maximumComponentLength,
            out uint fileSystemFlags,
            StringBuilder? fileSystemNameBuffer,
            int fileSystemNameSize);
    }
}
