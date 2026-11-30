namespace JFSForge.Core.PrimeiraFiada.Linhas
{
    /// <summary>
    /// Papel que uma peça cumpre na modulação. As regras falam em papéis, nunca em medidas:
    /// cada linha de blocos diz qual comprimento cumpre cada papel (D14).
    /// </summary>
    public enum PapelPeca
    {
        /// <summary>Bloco inteiro do miolo (ritmo do módulo).</summary>
        Inteiro,

        /// <summary>Meio-bloco.</summary>
        Meio,

        /// <summary>Peça da quina no canto em L, na fiada em que a parede passa.</summary>
        Canto,

        /// <summary>Peça centrada no pé do T, na fiada em que a cabeça passa.</summary>
        T,

        /// <summary>Peça curta para fechar medidas fora do módulo.</summary>
        Compensador
    }
}
