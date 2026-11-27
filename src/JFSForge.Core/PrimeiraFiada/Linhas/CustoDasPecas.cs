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
    }

    /// <summary>
    /// Custo de uma peça conforme o lugar em que ela fica. Custo 0 = peça desejada ali; quanto maior, mais rara.
    /// null num lugar quer dizer que a peça é proibida ali.
    /// </summary>
    /// <param name="NoTrecho">Custo em posição comum do trecho.</param>
    /// <param name="NaQuina">Custo como peça da quina do L (null = proibida).</param>
    /// <param name="NaPontaLivre">Custo na ponta livre, fim de parede (null = proibida).</param>
    /// <param name="AvisarNoTrecho">Avisar o usuário quando a peça for usada em posição comum do trecho.</param>
    /// <param name="MaximoPorTrecho">Quantas dessas peças o gerador pode usar num trecho (o inteiro não tem limite).</param>
    /// <param name="PodeEncostarNo54">false = nunca na ponta que para encostada, perpendicular, no 54 de um T ou de uma cruz.</param>
    /// <param name="PodeFicarNaAmarracaoDoL">
    /// true = como compensador, pode ficar na ponta que para num L (perpendicular ao bloco que entra no nó) sem ser
    /// empurrado para o meio da parede.
    /// </param>
    /// <param name="EncostadaNaQuina">
    /// Custo extra quando a peça encosta numa quina de L: ao lado da peça da quina (parede que passa) ou como primeira
    /// peça da parede que para no L (perpendicular à quina).
    /// </param>
    public sealed record CustoDaPeca(
        double NoTrecho,
        double? NaQuina,
        double? NaPontaLivre,
        bool AvisarNoTrecho = false,
        int MaximoPorTrecho = 2,
        bool PodeEncostarNo54 = true,
        bool PodeFicarNaAmarracaoDoL = false,
        double EncostadaNaQuina = 0)
    {
        public double? No(LugarDaPeca lugar) => lugar switch
        {
            LugarDaPeca.NaQuina => NaQuina,
            LugarDaPeca.NaPontaLivre => NaPontaLivre,
            _ => NoTrecho,
        };
    }

    /// <summary>
    /// Tabela de custo das peças de uma linha (comprimento → custo por lugar). Fica no arquivo da linha
    /// (ex.: <see cref="Linha14"/>) porque é o que mais se calibra: mudar uma preferência de peça é mudar um número aqui.
    /// </summary>
    public sealed class TabelaDeCustoDasPecas
    {
        private readonly IReadOnlyDictionary<int, CustoDaPeca> custoPorComprimento;

        public TabelaDeCustoDasPecas(IReadOnlyDictionary<int, CustoDaPeca> custoPorComprimento)
        {
            this.custoPorComprimento = custoPorComprimento;
        }

        /// <summary>Custo da peça; peça fora da tabela custa zero em qualquer lugar e não pode ser quina.</summary>
        public CustoDaPeca Da(int comprimentoCm)
            => custoPorComprimento.TryGetValue(comprimentoCm, out var custo) ? custo : new CustoDaPeca(0, null, 0);

        public bool PodeSerQuina(PecaDaLinha peca) => Da(peca.ComprimentoCm).NaQuina != null;

        /// <summary>A peça é permitida nesse lugar (custo não nulo).</summary>
        public bool PermitidaNo(PecaDaLinha peca, LugarDaPeca lugar) => Da(peca.ComprimentoCm).No(lugar) != null;
    }
}
