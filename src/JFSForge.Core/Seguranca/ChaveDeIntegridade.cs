namespace JFSForge.Core.Seguranca
{
    /// <summary>
    /// Chave do HMAC da Camada 2. Fica no <c>JFSForge.Core</c> de propósito: é o assembly que a
    /// Camada 6 vai ofuscar 100% (nada carregado por nome), inclusive com cifragem de constantes.
    /// Até a Camada 6 entrar, esta chave é legível no IL — o que basta para o alvo da Camada 2
    /// (detectar edição manual casual do arquivo/registro). A barreira inquebrável é a Camada 5
    /// (licença assinada com chave privada que nunca viaja).
    /// </summary>
    internal static class ChaveDeIntegridade
    {
        internal static byte[] Hmac { get; } =
        {
            0x7A, 0xC4, 0x19, 0x5E, 0x8B, 0x2D, 0xF0, 0x61,
            0x3C, 0xA7, 0x4D, 0x90, 0x12, 0xE6, 0x5B, 0x88,
            0x2F, 0xD1, 0x64, 0x09, 0xBC, 0x73, 0x1A, 0xE5,
            0x46, 0x98, 0x0B, 0xC2, 0x57, 0x3E, 0xA9, 0x14,
        };
    }
}
