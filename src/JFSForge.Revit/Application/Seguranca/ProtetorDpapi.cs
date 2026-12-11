using System;
using System.Security.Cryptography;
using System.Text;

namespace JFSForge.Revit.Application.Seguranca
{
    /// <summary>
    /// Camada 2 — cifragem com DPAPI em escopo de MÁQUINA: o blob só descifra na mesma máquina
    /// (reforça o anti-copiar). Uma entropia fixa funciona como segredo secundário. Windows-only,
    /// por isso fica no Revit (fora do Core puro/testável). Nunca lança: falha vira <c>null</c>.
    /// </summary>
    internal static class ProtetorDpapi
    {
        private static readonly byte[] Entropia =
        {
            0x51, 0x8D, 0x2C, 0xB4, 0x6F, 0x1A, 0xE3, 0x97,
            0x05, 0xC8, 0x3B, 0xD2, 0x7E, 0x40, 0xA6, 0x19,
        };

        public static string? Proteger(string texto)
        {
            try
            {
                var dados = Encoding.UTF8.GetBytes(texto);
                var cifrado = ProtectedData.Protect(dados, Entropia, DataProtectionScope.LocalMachine);
                return Convert.ToBase64String(cifrado);
            }
            catch
            {
                return null;
            }
        }

        public static string? Desproteger(string base64)
        {
            try
            {
                var cifrado = Convert.FromBase64String(base64);
                var dados = ProtectedData.Unprotect(cifrado, Entropia, DataProtectionScope.LocalMachine);
                return Encoding.UTF8.GetString(dados);
            }
            catch
            {
                return null; // blob corrompido, de outra máquina, ou entropia errada
            }
        }
    }
}
