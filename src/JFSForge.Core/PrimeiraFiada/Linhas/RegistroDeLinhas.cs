namespace JFSForge.Core.PrimeiraFiada.Linhas
{
    /// <summary>
    /// Lista das linhas de blocos conhecidas pelo plugin.
    /// Para acrescentar uma linha: criar o arquivo dela (como <see cref="Linha14"/>) e incluir uma linha em <see cref="Todas"/>.
    /// </summary>
    public static class RegistroDeLinhas
    {
        public static IReadOnlyList<LinhaDeBlocos> Todas { get; } = new[]
        {
            Linha14.Criar(),
            Linha19.Criar(),
        };

        public static LinhaDeBlocos? PorId(string id)
            => Todas.FirstOrDefault(linha => string.Equals(linha.Id, id, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Linha cuja espessura coincide com a largura do núcleo da parede, dentro da tolerância.
        /// Retorna null quando nenhuma linha serve (ex.: núcleo de 11,5 cm) — a parede é ignorada com aviso (D3).
        /// </summary>
        public static LinhaDeBlocos? PorEspessura(double espessuraCm, double toleranciaCm)
            => Todas
                .Where(linha => Math.Abs(linha.EspessuraCm - espessuraCm) <= toleranciaCm)
                .OrderBy(linha => Math.Abs(linha.EspessuraCm - espessuraCm))
                .FirstOrDefault();
    }
}
