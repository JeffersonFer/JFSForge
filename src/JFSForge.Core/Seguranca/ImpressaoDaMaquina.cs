using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace JFSForge.Core.Seguranca
{
    /// <summary>
    /// Camada 3 — impressão da máquina (anti-copiar). Parte pura e testável: combina componentes
    /// (MachineGuid, serial do volume, etc., coletados no Revit) num hash SHA-256 estável.
    ///
    /// Regras: componentes vazios/em branco são ignorados; normaliza com Trim + maiúsculas; a ORDEM
    /// dos componentes importa (o coletor passa sempre na mesma ordem). Se não sobrar nenhum
    /// componente, devolve string vazia — aí o selo HMAC não fica amarrado à máquina (degrada sem
    /// bloquear, em vez de inventar uma impressão instável).
    /// </summary>
    public static class ImpressaoDaMaquina
    {
        private const string Tag = "JFSForge/impressao/v1";

        public static string Calcular(params string?[] componentes)
        {
            var limpos = (componentes ?? Array.Empty<string?>())
                .Select(c => c?.Trim().ToUpperInvariant())
                .Where(c => !string.IsNullOrEmpty(c))
                .ToList();

            if (limpos.Count == 0)
                return string.Empty;

            var entrada = Tag + "|" + string.Join("|", limpos);
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(entrada));
            return Convert.ToHexString(hash).ToLowerInvariant();
        }
    }
}
