using System;
using System.Collections.Generic;
using System.IO;
using JFSForge.Core.Seguranca;

namespace JFSForge.Revit.Application.Seguranca
{
    /// <summary>
    /// Camada 4 — varre artefatos do sistema para achar o instante real mais recente (piso do relógio),
    /// mesmo que o estado guardado tenha sido apagado. Olha %TEMP%, Prefetch, os journals do Revit e a
    /// própria pasta do plugin. Tudo em UTC. Nunca lança: falha vira ausência de piso.
    ///
    /// Robustez contra falso-positivo: ignora mtimes mais no futuro que <see cref="ParametrosDeRelogio.TetoFuturo"/>
    /// (arquivos corrompidos/mal-datados), e o piso é comparado com folga grande
    /// (<see cref="ParametrosDeRelogio.ToleranciaPisoSistema"/>) por ser uma fonte não autenticada.
    /// A varredura é só o topo de cada pasta e limitada a <see cref="MaxEntradas"/> entradas (custo baixo).
    /// </summary>
    internal static class ColetorDeArtefatos
    {
        private const int MaxEntradas = 500;

        public static DateTime? PisoDoSistemaUtc(DateTime agoraUtc, ParametrosDeRelogio parametros)
        {
            DateTime? piso = null;
            var teto = agoraUtc + parametros.TetoFuturo;

            foreach (var pasta in Pastas())
                piso = Maior(piso, MaisNovoDaPasta(pasta, teto));

            return piso;
        }

        private static IEnumerable<string> Pastas()
        {
            yield return Path.GetTempPath();
            yield return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            yield return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Autodesk", "Revit");
            yield return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Prefetch");
            yield return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "JFSForge");
        }

        private static DateTime? MaisNovoDaPasta(string pasta, DateTime teto)
        {
            try
            {
                if (string.IsNullOrEmpty(pasta) || !Directory.Exists(pasta))
                    return null;

                DateTime? maior = FiltrarTeto(Directory.GetLastWriteTimeUtc(pasta), teto);

                var contador = 0;
                foreach (var entrada in Directory.EnumerateFileSystemEntries(pasta))
                {
                    if (contador++ >= MaxEntradas)
                        break;
                    try { maior = Maior(maior, FiltrarTeto(File.GetLastWriteTimeUtc(entrada), teto)); }
                    catch { /* entrada inacessível: ignora */ }
                }

                return maior;
            }
            catch
            {
                return null; // pasta inacessível (ex.: Prefetch sem admin)
            }
        }

        private static DateTime? FiltrarTeto(DateTime mtimeUtc, DateTime teto) =>
            mtimeUtc > teto ? (DateTime?)null : mtimeUtc;

        private static DateTime? Maior(DateTime? a, DateTime? b)
        {
            if (a is null) return b;
            if (b is null) return a;
            return a.Value >= b.Value ? a : b;
        }
    }
}
