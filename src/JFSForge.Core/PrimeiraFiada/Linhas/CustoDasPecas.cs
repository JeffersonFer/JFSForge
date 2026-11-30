namespace JFSForge.Core.PrimeiraFiada.Linhas
{
    /// <summary>Onde a peça está dentro do trecho que está sendo preenchido.</summary>
    public enum LugarDaPeca
    {
        /// <summary>Qualquer posição comum do trecho (inclui junto de encontro e de peça fixa).</summary>
        NoTrecho,

        /// <summary>Primeira ou última peça numa ponta em que a parede passa no canto (atravessa a outra parede).</summary>
        NaQuina,

        /// <summary>Primeira ou última peça numa ponta livre (fim de parede sem encontro).</summary>
        NaPontaLivre,

        /// <summary>Inteira dentro de um vão que puxa compensadores (D17): some no recorte (porta) ou fica sob a janela.</summary>
        NoVao,

        /// <summary>Encostada no batente de um vão, pelo lado de fora, com a junta no batente (D17).</summary>
        NoBatente,
    }

    /// <summary>
    /// Tudo o que é específico de UMA peça nas regras: quanto custa em cada lugar, onde é proibida, que cuidados ela pede.
    /// Custo 0 = peça desejada; quanto maior, mais rara. Custo null num lugar = peça proibida ali.
    /// </summary>
    /// <remarks>
    /// Cada linha de blocos preenche uma dessas por peça, no arquivo da linha (ex.: <see cref="Linha14x39"/>).
    /// Valores que não dependem da peça (por peça usada, por cm de folga, amarração) ficam em <see cref="PesosDaLinha"/>.
    /// </remarks>
    public sealed record CustoDaPeca
    {
        // ── Custo por lugar ─────────────────────────────────────────────────────────────

        /// <summary>Custo em posição comum do trecho.</summary>
        public required double NoTrecho { get; init; }

        /// <summary>Custo como peça da quina do L (a que atravessa a outra parede). null = proibida na quina.</summary>
        [Newtonsoft.Json.JsonProperty(NullValueHandling = Newtonsoft.Json.NullValueHandling.Include)] // null = proibida: precisa ir para o JSON
        public double? NaQuina { get; init; }

        /// <summary>Custo na ponta livre (fim de parede). null = proibida na ponta livre.</summary>
        [Newtonsoft.Json.JsonProperty(NullValueHandling = Newtonsoft.Json.NullValueHandling.Include)] // null = proibida: precisa ir para o JSON
        public double? NaPontaLivre { get; init; }

        /// <summary>
        /// Custo inteira faceando o batente de uma porta ou janela, pelo lado de fora (D17): termina no batente e o bloco de
        /// dentro do vão começa a uma junta dele. null = proibida faceando (não elimina: paga
        /// <see cref="PesosDaLinha.PecaRuimNoBatente"/>, com aviso). Linha 14: 39 e 34; 54 raro; nunca 19 inteiro.
        /// </summary>
        [Newtonsoft.Json.JsonProperty(NullValueHandling = Newtonsoft.Json.NullValueHandling.Include)] // null = proibida: precisa ir para o JSON
        public double? NoBatente { get; init; }

        /// <summary>
        /// Custo como sobra no batente (D17): o bloco que atravessa o batente é recortado pelo compatibilizador, que põe esta
        /// peça encostada no batente e a diferença na junta de fora. null = esta peça não pode ser a sobra. Linha 14: 19,
        /// 34 e 39 (o 19 do batente é sempre o compatibilizador que coloca).
        /// </summary>
        [Newtonsoft.Json.JsonProperty(NullValueHandling = Newtonsoft.Json.NullValueHandling.Include)] // null = não pode: precisa ir para o JSON
        public double? SobraNoBatente { get; init; }

        /// <summary>
        /// Custo inteira dentro de um vão que puxa compensadores (D17), no lugar do custo no trecho. Menor que no trecho para
        /// levar os compensadores para dentro do vão (somem no recorte), mas nunca zero: compensador sempre com moderação.
        /// </summary>
        public double NoVao { get; init; }

        // ── Custos extras por vizinhança ────────────────────────────────────────────────

        /// <summary>Custo extra quando a peça não está no meio do trecho (entre inteiros). Usado para empurrar compensadores para o meio.</summary>
        public double ForaDoMeioDaParede { get; init; }

        /// <summary>Custo extra quando a peça encosta, em linha, num 54 (o fixo do T/cruz ou um 54 do próprio trecho).</summary>
        public double AoLadoDo54 { get; init; }

        /// <summary>
        /// Custo extra quando a peça encosta numa quina de L: ao lado da peça da quina (parede que passa) ou como primeira
        /// peça da parede que para no L (perpendicular à quina).
        /// </summary>
        public double EncostadaNaQuina { get; init; }

        // ── Permissões ──────────────────────────────────────────────────────────────────

        /// <summary>
        /// false = a peça nunca é colocada entre os nós (trecho, quina do L, ponta livre, batente, vão): o usuário a desligou
        /// para esta linha (D22). A peça fixa de um nó (54 do T/cruz) continua. O inteiro nunca é desligado.
        /// </summary>
        public bool UsarEntreOsNos { get; init; } = true;

        /// <summary>
        /// false = a peça nunca é colocada nas pontas soltas (trechos com extremidade livre, sem nó na ponta): o usuário a
        /// desligou para esta linha. Independente de <see cref="UsarEntreOsNos"/>. O inteiro nunca é desligado.
        /// Ainda não consumido pelo gerador: a semântica do filtro na modulação será confirmada antes de ligá-lo.
        /// </summary>
        public bool UsarNasPontasSoltas { get; init; } = true;

        /// <summary>false = nunca na ponta que para encostada, perpendicular, no 54 de um T ou de uma cruz.</summary>
        public bool PodeEncostarNo54Perpendicular { get; init; } = true;

        /// <summary>true = na ponta que para num L (perpendicular ao bloco que entra no nó) não paga <see cref="ForaDoMeioDaParede"/>.</summary>
        public bool PodeFicarNaAmarracaoDoL { get; init; }

        // ── Outros ──────────────────────────────────────────────────────────────────────

        /// <summary>Avisar o usuário quando a peça for usada em posição comum do trecho (ex.: 19 fora da ponta livre).</summary>
        public bool AvisarNoTrecho { get; init; }

        /// <summary>Quantas dessas peças o gerador pode usar num trecho (o inteiro não tem limite).</summary>
        public int MaximoPorTrecho { get; init; } = 2;

        public double? No(LugarDaPeca lugar) => lugar switch
        {
            LugarDaPeca.NaQuina => NaQuina,
            LugarDaPeca.NaPontaLivre => NaPontaLivre,
            LugarDaPeca.NoVao => NoVao,
            LugarDaPeca.NoBatente => NoBatente,
            _ => NoTrecho,
        };
    }

    /// <summary>
    /// Tabela de custo das peças de uma linha (comprimento → <see cref="CustoDaPeca"/>). Fica no arquivo da linha porque é
    /// o que mais se calibra: mudar uma preferência de peça é mudar um número ali.
    /// </summary>
    public sealed class TabelaDeCustoDasPecas
    {
        private static readonly CustoDaPeca PecaForaDaTabela = new() { NoTrecho = 0, NaQuina = null, NaPontaLivre = 0, NoBatente = 0, SobraNoBatente = 0, NoVao = 0 };

        private readonly IReadOnlyDictionary<int, CustoDaPeca> custoPorComprimento;

        public TabelaDeCustoDasPecas(IReadOnlyDictionary<int, CustoDaPeca> custoPorComprimento)
        {
            this.custoPorComprimento = custoPorComprimento;
        }

        /// <summary>Cópia da tabela (comprimento → custo), para a configuração editar sem mexer na de fábrica.</summary>
        public Dictionary<int, CustoDaPeca> Copiar()
            => custoPorComprimento.ToDictionary(item => item.Key, item => item.Value with { });

        /// <summary>A mesma tabela com todas as peças em uso (entre os nós e nas pontas soltas), para o fallback de trecho vazio.</summary>
        public TabelaDeCustoDasPecas ComTodosEmUso()
            => new(custoPorComprimento.ToDictionary(item => item.Key, item => item.Value with { UsarEntreOsNos = true, UsarNasPontasSoltas = true }));

        /// <summary>Custo da peça; peça fora da tabela custa zero no trecho e na ponta livre e não pode ser quina.</summary>
        public CustoDaPeca Da(int comprimentoCm)
            => custoPorComprimento.TryGetValue(comprimentoCm, out var custo) ? custo : PecaForaDaTabela;

        public CustoDaPeca Da(PecaDaLinha peca) => Da(peca.ComprimentoCm);

        public bool PodeSerQuina(PecaDaLinha peca) => Da(peca).NaQuina != null;

        /// <summary>A peça é permitida nesse lugar (custo não nulo).</summary>
        public bool PermitidaNo(PecaDaLinha peca, LugarDaPeca lugar) => Da(peca).No(lugar) != null;
    }
}
