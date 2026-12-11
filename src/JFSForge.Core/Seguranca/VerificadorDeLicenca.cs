using System;
using System.Security.Cryptography;
using System.Text;

namespace JFSForge.Core.Seguranca
{
    public enum EstadoLicenca
    {
        /// <summary>Não há licença (ou a chave pública não está configurada).</summary>
        Ausente,

        /// <summary>Estrutura/assinatura inválida: forjada, corrompida, ou de outra chave.</summary>
        Invalida,

        /// <summary>Assinatura válida, mas a impressão não é a desta máquina (licença de outro PC).</summary>
        OutraMaquina,

        /// <summary>Assinatura válida e máquina certa, mas já passou da validade.</summary>
        Expirada,

        /// <summary>Tudo confere: autoriza.</summary>
        Valida,
    }

    public readonly record struct ResultadoLicenca(EstadoLicenca Estado, Licenca? Licenca);

    /// <summary>
    /// Camada 5 — lado da CHAVE PÚBLICA (vai no plugin). Confere assinatura + impressão da máquina +
    /// validade. Sem a chave privada do autor é impossível forjar validade/máquina. Pura e testável.
    /// </summary>
    public static class VerificadorDeLicenca
    {
        public static ResultadoLicenca Verificar(
            string? conteudoLic, byte[]? chavePublicaSpki, string impressaoMaquinaAtual, DateTime agoraUtc)
        {
            if (string.IsNullOrWhiteSpace(conteudoLic))
                return new ResultadoLicenca(EstadoLicenca.Ausente, null);

            if (chavePublicaSpki is null || chavePublicaSpki.Length == 0)
                return new ResultadoLicenca(EstadoLicenca.Ausente, null); // feature não configurada

            // Estrutura: {assinaturaBase64}|{canonico}
            var i = conteudoLic.IndexOf('|');
            if (i <= 0 || i == conteudoLic.Length - 1)
                return new ResultadoLicenca(EstadoLicenca.Invalida, null);

            var assinaturaBase64 = conteudoLic.Substring(0, i);
            var canonico = conteudoLic.Substring(i + 1);

            byte[] assinatura;
            try { assinatura = Convert.FromBase64String(assinaturaBase64); }
            catch (FormatException) { return new ResultadoLicenca(EstadoLicenca.Invalida, null); }

            if (!AssinaturaConfere(canonico, assinatura, chavePublicaSpki))
                return new ResultadoLicenca(EstadoLicenca.Invalida, null);

            var licenca = Licenca.TentarDoCanonico(canonico);
            if (licenca is null)
                return new ResultadoLicenca(EstadoLicenca.Invalida, null);

            if (!string.Equals(licenca.ImpressaoMaquina, impressaoMaquinaAtual, StringComparison.Ordinal))
                return new ResultadoLicenca(EstadoLicenca.OutraMaquina, licenca);

            if (agoraUtc > licenca.ValidadeUtc)
                return new ResultadoLicenca(EstadoLicenca.Expirada, licenca);

            return new ResultadoLicenca(EstadoLicenca.Valida, licenca);
        }

        private static bool AssinaturaConfere(string canonico, byte[] assinatura, byte[] chavePublicaSpki)
        {
            try
            {
                using var ecdsa = ECDsa.Create();
                ecdsa.ImportSubjectPublicKeyInfo(chavePublicaSpki, out _);
                return ecdsa.VerifyData(Encoding.UTF8.GetBytes(canonico), assinatura, HashAlgorithmName.SHA256);
            }
            catch
            {
                return false; // chave pública inválida, etc.
            }
        }
    }
}
