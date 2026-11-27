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

        /// <summary>
        /// Preferência das peças (custo; 0 = desejada). Ordem combinada com o usuário:
        /// 39 (alvo) → 34 e 4 (o mínimo possível) → 9 (último caso) → 54 na quina do L (raro) → 19 (quase nunca, com aviso).
        /// O 19 é a peça normal da ponta livre (fim de parede). O 39 e o 54 também podem fazer a quina do L, além do 34.
        /// 4 e 9 nunca na ponta livre (vão para o meio da parede). O 9 nunca encosta, perpendicular, no 54 de um T ou cruz.
        /// O 4 pode ficar na amarração do L (perpendicular ao bloco que entra no nó). O 9 encostado numa quina é raríssimo.
        /// </summary>
        public static TabelaDeCustoDasPecas CustoDasPecas { get; } = new(new Dictionary<int, CustoDaPeca>
        {
            //                 no trecho   na quina   na ponta livre
            [39] = new CustoDaPeca(0,       0,         0),
            [34] = new CustoDaPeca(10,      0,         10, MaximoPorTrecho: 4),
            [4]  = new CustoDaPeca(10,      null,      null, MaximoPorTrecho: 4, PodeFicarNaAmarracaoDoL: true),
            [9]  = new CustoDaPeca(30,      null,      null, PodeEncostarNo54: false, EncostadaNaQuina: 250),
            [54] = new CustoDaPeca(100,     100,       100),
            [19] = new CustoDaPeca(300,     null,      0, AvisarNoTrecho: true),
        });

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
            })
        {
            CustoDasPecas = CustoDasPecas,
        };
    }
}
