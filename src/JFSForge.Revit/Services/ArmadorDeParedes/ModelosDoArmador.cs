using Autodesk.Revit.DB;

namespace JFSForge.Revit.Services.ArmadorDeParedes
{
    /// <summary>
    /// Regras do Armador que a janela deixa ajustar (Configurações). Os padrões reproduzem o comando original.
    /// </summary>
    internal sealed record RegrasDoArmador
    {
        /// <summary>Tipo (Structural Framing) do aço horizontal instanciado.</summary>
        public string NomeDoTipoDoAco { get; init; } = "Ø 10";

        /// <summary>Tipo (Structural Framing) do aço das portas/janelas lintel.</summary>
        public string NomeDoTipoDoAcoLintel { get; init; } = "Ø 12.5";

        /// <summary>Porta/janela cujo tipo tem este Modelo é um lintel (vazio = nenhuma).</summary>
        public string ModeloDoLintel { get; init; } = "Lintel";

        /// <summary>
        /// True: o lintel vira uma cinta da parede inteira na cota dos blocos acima do vão. False: aço só no vão, como
        /// uma verga (com o apoio de cada lado).
        /// </summary>
        public bool LintelComoCinta { get; init; }

        /// <summary>As barras do lintel recebem barra dupla (parâmetro de instância "Barra Dupla" marcado).</summary>
        public bool LintelComBarraDupla { get; init; } = true;

        /// <summary>Trecho de cinta mais curto que isso (entre aberturas) não vira barra.</summary>
        public double ComprimentoMinimoCm { get; init; } = 15;

        /// <summary>Vão até este valor usa o apoio curto; acima, o apoio longo.</summary>
        public double VaoLimiteCm { get; init; } = 100;
        public double ApoioVaoCurtoCm { get; init; } = 15;
        public double ApoioVaoLongoCm { get; init; } = 30;

        /// <summary>Apoio da contraverga de cada lado da janela.</summary>
        public double ExtensaoContravergaCm { get; init; } = 15;

        /// <summary>Quanto a barra cresce na ponta que dobra para dentro de uma parede encontrada.</summary>
        public double AcrescimoNaDobraCm { get; init; } = 5;

        /// <summary>Distância entre camadas no detalhamento (H_DETALHE).</summary>
        public double EspacamentoDoDetalhamentoCm { get; init; } = 50;

        /// <summary>Comprimento total máximo de uma barra (comercial), com dobras e transpasses. Acima disso, emenda.</summary>
        public double ComprimentoMaximoCm { get; init; } = 1200;

        /// <summary>Comprimento total mínimo da última barra de uma emenda: menor que isso, a anterior encolhe.</summary>
        public double ComprimentoMinimoDaEmendaCm { get; init; } = 100;

        /// <summary>Quanto o H_DETALHE de barras vizinhas numa emenda se desencontra (uma sim, uma não).</summary>
        public double DesencontroDoDetalhamentoCm { get; init; } = 10;

        /// <summary>Transpasse de cada barra depois da emenda, por tipo de aço (nome); sem valor = 30 cm.</summary>
        public Dictionary<string, double> TranspassePorBitolaCm { get; init; } = new();

        public const double TranspassePadraoCm = 30;

        public double TranspasseCm(string nomeDoTipo) =>
            TranspassePorBitolaCm.TryGetValue(nomeDoTipo, out var cm) ? cm : TranspassePadraoCm;
    }

    /// <summary>
    /// Um caso (card da janela): paredes que recebem as mesmas cintas, as mesmas opções de verga e a mesma
    /// referência de detalhamento. Cotas medidas da base de cada parede (cm), para um caso servir em vários pavimentos.
    /// CintasSoNoTrechoExternoCm: as cotas de CintasCm que, em parede só em parte no perímetro, ficam só no trecho externo.
    /// </summary>
    internal sealed record CasoDoArmador(
        string Id,
        string Nome,
        IReadOnlyList<ElementId> Paredes,
        IReadOnlyList<double> CintasCm,
        IReadOnlyList<double> CintasSoNoTrechoExternoCm,
        double ReferenciaCm,
        bool VergasEmPortas,
        bool VergasEmJanelas,
        bool Contravergas,
        bool MarcarCanaleta);

    /// <summary>O que o processamento de um caso criou e o que não deu certo.</summary>
    internal sealed class ResultadoDoCaso
    {
        public ResultadoDoCaso(string id) => Id = id;

        public string Id { get; }
        public int Cintas { get; set; }
        public int Vergas { get; set; }
        public int Contravergas { get; set; }
        /// <summary>Barras de lintel (como cinta ou só no vão), com o aço do lintel.</summary>
        public int Linteis { get; set; }
        /// <summary>Blocos em grupo: a canaleta fica a cargo do usuário.</summary>
        public int BlocosEmGrupo { get; set; }
        /// <summary>Vergas/contravergas puladas porque já caem na cota de uma cinta.</summary>
        public int AberturasNaCotaDaCinta { get; set; }
        /// <summary>Aço horizontal que já estava nas paredes e foi apagado antes de armar (a limpeza).</summary>
        public int AcosApagados { get; set; }
        /// <summary>Emendas com transpasse (barras acima do comprimento máximo divididas).</summary>
        public int Emendas { get; set; }
        /// <summary>True se nenhuma parede do caso foi armada (ex.: todas têm aço horizontal em grupo).</summary>
        public bool Impedido { get; set; }

        /// <summary>Blocos que este processamento passou para SP_CANALETA = 1.</summary>
        public int BlocosMarcados { get; set; }

        public List<string> Erros { get; } = new();
    }

    /// <summary>
    /// Tudo o que o Armador guarda no projeto: só o estado da janela. O aço criado não é registrado: reprocessar limpa
    /// as paredes (LimpadorDeParedes) e arma de novo, então o modelo é a única verdade sobre o aço de cada parede.
    /// </summary>
    internal sealed class DadosDoArmador
    {
        /// <summary>Estado da janela (JSON da interface, opaco para o Revit): paredes, casos, configurações.</summary>
        public string? EstadoDaJanela { get; set; }
    }
}
