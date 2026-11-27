namespace JFSForge.Core.PrimeiraFiada.Linhas
{
    /// <summary>
    /// Linha de 14 cm (módulo 40).
    /// A espessura (14) não é meio módulo, por isso existem peças especiais:
    /// canto 34 = 14 + 1 + 19 e T 54 = 19 + 1 + 14 + 1 + 19.
    /// </summary>
    public static class Linha14
    {
        public const string Id = "14";

        public static LinhaDeBlocos Criar() => new LinhaDeBlocos(
            id: Id,
            nome: "Linha 14",
            espessuraCm: 14,
            moduloCm: 40,
            alturaFiadaCm: 20,
            juntaCm: 1,
            pecas: new[]
            {
                new PecaDaLinha(54, "TBL14X54", PapelPeca.T),
                new PecaDaLinha(39, "TBL14X39", PapelPeca.Inteiro),
                new PecaDaLinha(34, "TBL14X34", PapelPeca.Canto),
                new PecaDaLinha(19, "TBL14X19", PapelPeca.Meio),
                new PecaDaLinha(9, "TBL9X19", PapelPeca.Compensador),
                new PecaDaLinha(4, "TBL4X19", PapelPeca.Compensador),
            });
    }
}
