using System;

namespace JFSForge.Core.Seguranca
{
    /// <summary>
    /// Chave PÚBLICA da licença (Camada 5), embutida no plugin. Não é segredo — só serve para
    /// CONFERIR assinaturas; forjar exige a chave PRIVADA, que fica com o autor e nunca viaja aqui.
    ///
    /// Até o autor gerar o par real (via <see cref="AssinadorDeLicenca.GerarParDeChaves"/>) e colar a
    /// pública (SubjectPublicKeyInfo em Base64) aqui, isto fica VAZIO — e, com a chave vazia, nenhuma
    /// licença autoriza (o plugin segue só no trial das Camadas 0–4). Trocar depois é uma linha.
    /// </summary>
    public static class ChavePublicaLicenca
    {
        /// <summary>Base64 do SubjectPublicKeyInfo da chave pública ECDSA P-256. Vazio = não configurada.</summary>
        public const string Base64 = "";

        public static byte[] Spki =>
            string.IsNullOrEmpty(Base64) ? Array.Empty<byte>() : Convert.FromBase64String(Base64);
    }
}
