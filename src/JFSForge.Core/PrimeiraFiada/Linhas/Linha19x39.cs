namespace JFSForge.Core.PrimeiraFiada.Linhas
{
    /// <summary>
    /// Linha 19 × 39: bloco de 19 cm de espessura e 39 cm de comprimento (módulo 40).
    /// A espessura (19) é meio módulo, então o bloco inteiro já resolve o canto (39 = 19 + 1 + 19).
    /// </summary>
    /// <remarks>
    /// Mesmas três seções da <see cref="Linha14x39"/> (peças, pesos, limites).
    /// PROVISÓRIA: ainda não revisada com o usuário (a revisão começou pela linha 14); 4 e 9 seguem as regras da linha 14.
    /// Peça de T ainda a definir. Nomes dos tipos herdados do LHAlvenaria — confirmar no template.
    /// </remarks>
    public static class Linha19x39
    {
        public const string Id = "19x39";

        // ═══ 1. PEÇAS ══════════════════════════════════════════════════════════════════

        public static TabelaDeCustoDasPecas CustoDasPecas { get; } = new(new Dictionary<int, CustoDaPeca>
        {
            [39] = new()
            {
                NoTrecho = 0,
                NaQuina = 0,
                NaPontaLivre = 0,
                NoBatente = 0,
                SobraNoBatente = 0,
                NoVao = 0,
            },
            [19] = new()
            {
                NoTrecho = 5,
                NaQuina = null,             // proibido
                NaPontaLivre = 0,
                NoBatente = 0,
                SobraNoBatente = 0,
                NoVao = 5,
            },
            [9] = new()
            {
                NoTrecho = 40,             // D24: um pouco mais raro (era 30)
                NaQuina = null,             // proibido
                NaPontaLivre = null,        // proibido
                NoBatente = null,           // nunca faceando o batente
                SobraNoBatente = null,
                NoVao = 15,                // D24: era 10
                ForaDoMeioDaParede = 50,
                AoLadoDo54 = 200,
                EncostadaNaQuina = 250,
                PodeEncostarNo54Perpendicular = false,
            },
            [4] = new()
            {
                NoTrecho = 15,             // D24: um pouco mais raro (era 10)
                NaQuina = null,             // proibido
                NaPontaLivre = null,        // proibido
                NoBatente = null,           // nunca faceando o batente
                SobraNoBatente = null,
                NoVao = 10,                // D24: era 5
                ForaDoMeioDaParede = 50,
                AoLadoDo54 = 200,
                PodeFicarNaAmarracaoDoL = true,
                MaximoPorTrecho = 4,
            },
        });

        // ═══ 2. PESOS ══════════════════════════════════════════════════════════════════

        public static PesosDaLinha Pesos { get; } = new();

        // ═══ 3. LIMITES DO GERADOR ═════════════════════════════════════════════════════

        public static LimitesDoGerador Limites { get; } = new();

        public static LinhaDeBlocos Criar() => new LinhaDeBlocos(
            id: Id,
            nome: "Linha 19 × 39",
            espessuraCm: 19,
            moduloCm: 40,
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
            Pesos = Pesos,
            Limites = Limites,
        };
    }
}
