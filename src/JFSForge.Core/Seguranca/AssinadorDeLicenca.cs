using System;
using System.Security.Cryptography;
using System.Text;

namespace JFSForge.Core.Seguranca
{
    /// <summary>
    /// Camada 5 — lado da CHAVE PRIVADA (fica com o autor; NUNCA viaja no plugin). Gera o par de
    /// chaves e assina o <c>.lic</c>. Usado por testes e pela ferramenta de emissão de licenças.
    /// ECDSA P-256 + SHA-256; assinatura em IEEE P1363 (r‖s). Formato do <c>.lic</c>:
    /// <c>{assinaturaBase64}|{canonico}</c> (Base64 não tem '|', então o 1º '|' separa).
    /// </summary>
    public static class AssinadorDeLicenca
    {
        /// <summary>Gera um par: pública em SubjectPublicKeyInfo (p/ embutir), privada em PKCS#8 (p/ guardar em segredo).</summary>
        public static (byte[] PublicaSpki, byte[] PrivadaPkcs8) GerarParDeChaves()
        {
            using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            return (ecdsa.ExportSubjectPublicKeyInfo(), ecdsa.ExportPkcs8PrivateKey());
        }

        /// <summary>Assina a licença com a chave privada (PKCS#8) e devolve o conteúdo do <c>.lic</c>.</summary>
        public static string Assinar(Licenca licenca, byte[] chavePrivadaPkcs8)
        {
            if (licenca is null) throw new ArgumentNullException(nameof(licenca));

            var canonico = licenca.ParaCanonico();
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportPkcs8PrivateKey(chavePrivadaPkcs8, out _);
            var assinatura = ecdsa.SignData(Encoding.UTF8.GetBytes(canonico), HashAlgorithmName.SHA256);
            return Convert.ToBase64String(assinatura) + "|" + canonico;
        }
    }
}
