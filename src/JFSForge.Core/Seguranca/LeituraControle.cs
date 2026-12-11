using System;

namespace JFSForge.Core.Seguranca
{
    /// <summary>Resultado de ler um único armazém da Camada 1.</summary>
    public enum EstadoLeitura
    {
        /// <summary>O armazém existe e trouxe um registro válido.</summary>
        Presente,

        /// <summary>O armazém pôde ser acessado, mas não há registro (apagado ou nunca escrito).</summary>
        Ausente,

        /// <summary>
        /// Não deu para concluir nada: sem permissão, erro de I/O, ou conteúdo irreconhecível.
        /// É ignorado na decisão de fraude para não gerar falso-positivo (ex.: HKLM sem admin).
        /// A detecção de edição de conteúdo é papel da Camada 2 (HMAC).
        /// </summary>
        Inacessivel,
    }

    /// <summary>Uma leitura de armazém: o estado e, quando <see cref="EstadoLeitura.Presente"/>, o registro.</summary>
    public readonly record struct LeituraControle(EstadoLeitura Estado, RegistroControle? Registro)
    {
        public static LeituraControle DePresente(RegistroControle registro) =>
            new(EstadoLeitura.Presente, registro ?? throw new ArgumentNullException(nameof(registro)));

        public static LeituraControle Ausente => new(EstadoLeitura.Ausente, null);

        public static LeituraControle Inacessivel => new(EstadoLeitura.Inacessivel, null);
    }
}
