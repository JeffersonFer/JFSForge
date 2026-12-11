using System;
using System.Security.Cryptography;
using System.Text;

namespace JFSForge.Core.Seguranca
{
    /// <summary>
    /// Camada 2 (integridade) — parte verificável e pura: sela um conteúdo com HMAC-SHA256 e
    /// confere o selo. O formato selado é <c>{hmacBase64}|{conteudo}</c> — como Base64 nunca contém
    /// '|', o primeiro '|' separa com segurança o selo do conteúdo (que pode conter '|').
    ///
    /// <para><paramref name="dadosAssociados"/> entra no cálculo do HMAC mas <b>não</b> é guardado:
    /// serve para amarrar o selo a algo do ambiente (a impressão da máquina, na Camada 3). Se esse
    /// dado mudar (ex.: arquivo copiado para outro PC), o selo deixa de conferir.</para>
    ///
    /// A chave é injetada (testável com chaves arbitrárias); a chave real vive em
    /// <see cref="ChaveDeIntegridade"/> e é usada por <see cref="RegistroSelado"/>.
    /// </summary>
    public static class SeloHmac
    {
        private const char Separador = '|';
        private const string SeparadorDadosAssociados = "\u0001";

        /// <summary>Produz <c>{hmacBase64}|{conteudo}</c>.</summary>
        public static string Selar(string conteudo, byte[] chave, string dadosAssociados = "")
        {
            if (conteudo is null) throw new ArgumentNullException(nameof(conteudo));
            var mac = Calcular(conteudo, chave, dadosAssociados);
            return Convert.ToBase64String(mac) + Separador + conteudo;
        }

        /// <summary>
        /// Confere a estrutura e o HMAC. Retorna o conteúdo quando o selo é válido; <c>null</c> quando
        /// está malformado (sem separador / Base64 inválido) ou o HMAC não confere (conteúdo adulterado
        /// ou <paramref name="dadosAssociados"/> diferente). Quem precisa distinguir os dois casos usa
        /// <see cref="EstruturaValida"/> + <see cref="Confere"/>.
        /// </summary>
        public static string? AbrirVerificado(string? selado, byte[] chave, string dadosAssociados = "")
        {
            if (!EstruturaValida(selado, out var macBase64, out var conteudo))
                return null;
            return Confere(conteudo, macBase64, chave, dadosAssociados) ? conteudo : null;
        }

        /// <summary>Quebra <c>{hmacBase64}|{conteudo}</c> sem conferir o HMAC.</summary>
        public static bool EstruturaValida(string? selado, out string macBase64, out string conteudo)
        {
            macBase64 = string.Empty;
            conteudo = string.Empty;
            if (string.IsNullOrEmpty(selado))
                return false;

            var i = selado!.IndexOf(Separador);
            if (i <= 0 || i == selado.Length - 1)
                return false;

            macBase64 = selado.Substring(0, i);
            conteudo = selado.Substring(i + 1);
            return true;
        }

        /// <summary>Confere o HMAC do conteúdo contra o selo (comparação em tempo constante).</summary>
        public static bool Confere(string conteudo, string macBase64, byte[] chave, string dadosAssociados = "")
        {
            byte[] esperado;
            try { esperado = Convert.FromBase64String(macBase64); }
            catch (FormatException) { return false; }

            var atual = Calcular(conteudo, chave, dadosAssociados);
            return CryptographicOperations.FixedTimeEquals(atual, esperado);
        }

        private static byte[] Calcular(string conteudo, byte[] chave, string dadosAssociados)
        {
            using var hmac = new HMACSHA256(chave);
            var mensagem = Encoding.UTF8.GetBytes(conteudo + SeparadorDadosAssociados + (dadosAssociados ?? string.Empty));
            return hmac.ComputeHash(mensagem);
        }
    }
}
