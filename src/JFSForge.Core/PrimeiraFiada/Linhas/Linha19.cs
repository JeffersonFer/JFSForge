namespace JFSForge.Core.PrimeiraFiada.Linhas
{
    /// <summary>
    /// Linha de 19 cm (módulo 40).
    /// A espessura (19) é meio módulo, então o bloco inteiro já resolve o canto (39 = 19 + 1 + 19).
    /// </summary>
    /// <remarks>
    /// Peça de T ainda a definir (em aberto no docs/primeira-fiada.md).
    /// Nomes dos tipos herdados do LHAlvenaria — confirmar no template.
    /// </remarks>
    public static class Linha19
    {
        public const string Id = "19";

        /// <summary>
        /// Preferência das peças da linha 19. Provisória: ainda não revisada com o usuário (a revisão começou pela linha 14);
        /// 4 e 9 seguem as mesmas regras de lugar da linha 14.
        /// </summary>
        public static TabelaDeCustoDasPecas CustoDasPecas { get; } = new(new Dictionary<int, CustoDaPeca>
        {
            //                 no trecho   na quina   na ponta livre
            [39] = new CustoDaPeca(0,       0,         0),
            [19] = new CustoDaPeca(5,       null,      0),
            [9]  = new CustoDaPeca(30,      null,      null, PodeEncostarNo54: false, EncostadaNaQuina: 250),
            [4]  = new CustoDaPeca(10,      null,      null, MaximoPorTrecho: 4, PodeFicarNaAmarracaoDoL: true),
        });

        public static LinhaDeBlocos Criar() => new LinhaDeBlocos(
            id: Id,
            nome: "Linha 19",
            espessuraCm: 19,
            moduloCm: 40,
            alturaFiadaCm: 20,
            juntaCm: 1,
            pecas: new[]
            {
                new PecaDaLinha(39, "TBL19X39", PapelPeca.Inteiro, PapelPeca.Canto),
                new PecaDaLinha(19, "TBL19X19", PapelPeca.Meio),
                new PecaDaLinha(9, "TBL19X9X19", PapelPeca.Compensador),
                new PecaDaLinha(4, "TBL19X4X19", PapelPeca.Compensador),
            })
        {
            CustoDasPecas = CustoDasPecas,
        };
    }
}
