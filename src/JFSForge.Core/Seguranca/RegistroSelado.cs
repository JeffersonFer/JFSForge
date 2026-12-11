namespace JFSForge.Core.Seguranca
{
    /// <summary>Resultado de abrir um registro selado.</summary>
    public enum EstadoAbertura
    {
        /// <summary>Selo íntegro e conteúdo reconhecido.</summary>
        Valido,

        /// <summary>Estrutura ok, mas o HMAC não confere: conteúdo editado ou impressão de máquina diferente.</summary>
        Adulterado,

        /// <summary>Não dá para interpretar (sem separador, Base64 inválido, ou conteúdo íntegro porém de versão desconhecida).</summary>
        Malformado,
    }

    public readonly record struct ResultadoAbertura(EstadoAbertura Estado, RegistroControle? Registro);

    /// <summary>
    /// Camada 2 — sela/abre um <see cref="RegistroControle"/> com o HMAC de <see cref="SeloHmac"/> e a
    /// <see cref="ChaveDeIntegridade"/>. A <c>impressaoMaquina</c> entra como dado associado do HMAC
    /// (não é guardada): na Camada 2 vem vazia; a Camada 3 injeta a impressão real e o selo passa a
    /// não conferir em outro PC (anti-copiar). O DPAPI (escopo máquina) fica por fora, no Revit.
    /// </summary>
    public static class RegistroSelado
    {
        public static string Selar(RegistroControle registro, string impressaoMaquina = "") =>
            SeloHmac.Selar(registro.Serializar(), ChaveDeIntegridade.Hmac, impressaoMaquina);

        public static ResultadoAbertura Abrir(string? selado, string impressaoMaquina = "")
        {
            if (!SeloHmac.EstruturaValida(selado, out var macBase64, out var conteudo))
                return new ResultadoAbertura(EstadoAbertura.Malformado, null);

            if (!SeloHmac.Confere(conteudo, macBase64, ChaveDeIntegridade.Hmac, impressaoMaquina))
                return new ResultadoAbertura(EstadoAbertura.Adulterado, null);

            var registro = RegistroControle.TentarDesserializar(conteudo);
            return registro is null
                ? new ResultadoAbertura(EstadoAbertura.Malformado, null)
                : new ResultadoAbertura(EstadoAbertura.Valido, registro);
        }
    }
}
