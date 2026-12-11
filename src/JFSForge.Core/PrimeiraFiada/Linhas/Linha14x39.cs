namespace JFSForge.Core.PrimeiraFiada.Linhas
{
    /// <summary>
    /// Linha 14 × 39: bloco de 14 cm de espessura e 39 cm de comprimento (módulo 40).
    /// A espessura (14) não é meio módulo, por isso existem peças especiais:
    /// canto 34 = 14 + 1 + 19 e T 54 = 19 + 1 + 14 + 1 + 19.
    /// </summary>
    /// <remarks>
    /// Este arquivo tem TUDO o que se calibra nas regras da linha 14, em três seções:
    /// 1. PEÇAS — custo de cada peça por lugar e cuidados de cada uma;
    /// 2. PESOS — regras que não dependem da peça (por peça usada, folga, amarração);
    /// 3. LIMITES — quantas combinações o gerador testa.
    /// Escala de referência: 0 = desejado · 10–30 = aceitável · 50–100 = evitar · 200–300 = quase nunca · 10000 = junta a prumo.
    /// </remarks>
    public static class Linha14x39
    {
        public const string Id = "14x39";

        // ═══ 1. PEÇAS ══════════════════════════════════════════════════════════════════
        // Ordem combinada com o usuário: 39 (alvo) → 34 → 4 (o mínimo possível) → 9 (último caso); D24: 4 e 9 um pouco mais raros
        // → 54 na quina do L (raro) → 19 no trecho (quase nunca, com aviso).
        // 19 é a peça da ponta livre. Na quina do L valem 34, 39 e 54.
        // 4 e 9: nunca vizinhos (restrição, também nas aberturas: entre dois compensadores sempre um bloco), nunca na ponta livre, empurrados para o meio da parede, evitar ao lado do 54.
        // 9: nunca perpendicular ao 54 do T/cruz; raríssimo encostado na quina do L. O 4 pode ficar na amarração do L.
        // Aberturas (D17): faceando o batente (por fora, inteira) só 39 ou 34 — 54 muito raro, 19, 4 e 9 nunca; sobra do
        // recorte 19, 34 ou 39; dentro do vão os compensadores custam menos (somem no recorte), mas nunca zero.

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
            [34] = new()
            {
                NoTrecho = 10,
                NaQuina = 0,
                NaPontaLivre = 10,
                NoBatente = 0,
                SobraNoBatente = 0,
                NoVao = 5,
                MaximoPorTrecho = 4,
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
            [54] = new()
            {
                NoTrecho = 100,
                NaQuina = 100,
                NaPontaLivre = 100,
                NoBatente = 200,            // muito raro: só sem alternativa
                SobraNoBatente = null,
                NoVao = 20,
            },
            [19] = new()
            {
                NoTrecho = 300,
                NaQuina = null,             // proibido
                NaPontaLivre = 0,           // lugar normal do 19
                NoBatente = null,           // nunca 19 inteiro faceando: o 19 do batente é o compatibilizador que põe
                SobraNoBatente = 0,         // sobra de 19 no batente: o que o recorte deve deixar
                NoVao = 300,                // sob a janela fica à vista: como no trecho
                AvisarNoTrecho = true,
            },
        });

        // ═══ 2. PESOS ══════════════════════════════════════════════════════════════════

        public static PesosDaLinha Pesos { get; } = new()
        {
            PorPecaUsada = 1,
            PorCentimetroDeFolga = 4,
            PorCentimetroDeJuntaVariavel = 10,
            JuntaForaDaFaixaIdeal = 300,
            JuntaAPrumo = 10000,
            JuntaAPrumoAteCm = 3,
            AmarracaoFraca = 50,
            AmarracaoFracaAteCm = 15,
            AmarracaoMenorQueMeioBloco = 5,
        };

        // ═══ 3. LIMITES DO GERADOR ═════════════════════════════════════════════════════

        public static LimitesDoGerador Limites { get; } = new()
        {
            EspeciaisPorTrecho = 4,
            EspeciaisNoMeio = 2,
            DefasagemDaSegundaFiadaCm = 20,
            DeslocamentoMaximoDaPecaDeTCm = 20,      // o 54 ainda cobre a parede do T (20 + 14 + 20)
        };

        public static LinhaDeBlocos Criar() => new LinhaDeBlocos(
            id: Id,
            nome: "Linha 14 × 39",
            espessuraCm: 14,
            moduloCm: 40,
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
            Pesos = Pesos,
            Limites = Limites,
            // D25: 34 ao lado de 4 vira 39 (34 + 1 + 4 = 39), sempre.
            Fusoes = new[] { new FusaoDePecas(34, 4, 39) },
        };
    }
}
