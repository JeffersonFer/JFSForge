using JFSForge.Core.PrimeiraFiada.Catalogo;

namespace JFSForge.Core.PrimeiraFiada.Configuracao
{
    /// <summary>
    /// Todas as opções do lançamento da 1ª fiada (D9). Os valores iniciais de cada propriedade são o padrão de fábrica.
    /// </summary>
    /// <remarks>
    /// Gravada em duas camadas (projeto e "meu padrão"); ver <see cref="ConfiguracaoSerializador"/>.
    /// Ao acrescentar uma opção nova: dar a ela um valor inicial (fábrica). Configurações antigas, sem a opção, passam a usá-lo.
    /// Mudanças que alteram o significado de uma opção existente exigem incrementar <see cref="VersaoAtual"/>.
    /// </remarks>
    public sealed class ConfiguracaoPrimeiraFiada
    {
        /// <summary>Versão do formato gravado.</summary>
        public const int VersaoAtual = 1;

        public int Versao { get; set; } = VersaoAtual;

        public RegrasDeQuemPassa QuemPassa { get; set; } = new();

        public OpcoesForaDoModulo ForaDoModulo { get; set; } = new();

        public OpcoesDeOtimizacao Otimizacao { get; set; } = new();

        public Tolerancias Tolerancias { get; set; } = new();

        public CatalogoDeTipos Catalogo { get; set; } = CatalogoDeTipos.Fabrica();

        /// <summary>
        /// Ajustes por regra de modulação (Id da regra → ligada/peso). Regras sem entrada usam o próprio padrão de fábrica.
        /// </summary>
        public Dictionary<string, AjusteDeRegra> Regras { get; set; } = new();

        public static ConfiguracaoPrimeiraFiada Fabrica() => new();

        /// <summary>
        /// Traz para a faixa válida todos os valores numéricos e completa partes ausentes com o padrão de fábrica.
        /// Retorna a descrição de cada correção feita (vazio se estava tudo certo).
        /// </summary>
        public List<string> Validar()
        {
            var correcoes = new List<string>();

            QuemPassa ??= new RegrasDeQuemPassa();
            ForaDoModulo ??= new OpcoesForaDoModulo();
            Otimizacao ??= new OpcoesDeOtimizacao();
            Tolerancias ??= new Tolerancias();
            Catalogo ??= CatalogoDeTipos.Fabrica();
            Catalogo.CompletarComFabrica();
            Regras ??= new();

            ForaDoModulo.FolgaMaximaCm = Ajustar(ForaDoModulo.FolgaMaximaCm, OpcoesForaDoModulo.FaixaFolgaMaxima, "Folga máxima na ponta livre", correcoes);
            ForaDoModulo.AcrescimoMaximoPorJuntaCm = Ajustar(ForaDoModulo.AcrescimoMaximoPorJuntaCm, OpcoesForaDoModulo.FaixaAcrescimoPorJunta, "Acréscimo máximo por junta", correcoes);
            Otimizacao.Limiar = Ajustar(Otimizacao.Limiar, OpcoesDeOtimizacao.FaixaLimiar, "Limiar da otimização", correcoes);
            Tolerancias.Validar(correcoes);

            foreach (var par in Regras.ToList())
            {
                if (par.Value == null)
                {
                    Regras.Remove(par.Key);
                    continue;
                }

                par.Value.Peso = Ajustar(par.Value.Peso, AjusteDeRegra.FaixaPeso, $"Peso da regra {par.Key}", correcoes);
            }

            return correcoes;
        }

        internal static double Ajustar(double valor, FaixaValida faixa, string nome, List<string> correcoes)
        {
            if (faixa.Contem(valor))
                return valor;

            var ajustado = faixa.Ajustar(valor);
            correcoes.Add($"{nome}: {valor} fora de [{faixa.Minimo}, {faixa.Maximo}] {faixa.Unidade}; usado {ajustado}.");
            return ajustado;
        }
    }

    /// <summary>Quem passa na 1ª fiada, por tipo de nó, quando nenhuma parede do encontro tem blocos.</summary>
    public sealed class RegrasDeQuemPassa
    {
        public RegraDoL CantoL { get; set; } = RegraDoL.Horizontal;
        public RegraDoT T { get; set; } = RegraDoT.Cabeca;
        public RegraDaCruz Cruz { get; set; } = RegraDaCruz.Horizontal;
        public RegraDoObliquo Obliquo { get; set; } = RegraDoObliquo.MaisProximaDaHorizontal;
        public Desempate Desempate { get; set; } = Desempate.MaisAntiga;
    }

    public sealed class OpcoesForaDoModulo
    {
        public static readonly FaixaValida FaixaFolgaMaxima =
            new(0, 10, 3, "cm", "Maior folga aceita na ponta livre de um trecho fora do módulo.");

        public static readonly FaixaValida FaixaAcrescimoPorJunta =
            new(0, 2, 0.5, "cm", "Maior acréscimo aceito em cada junta ao distribuir a diferença.");

        public ComportamentoForaDoModulo Comportamento { get; set; } = ComportamentoForaDoModulo.FolgaNaPontaLivre;

        public double FolgaMaximaCm { get; set; } = FaixaFolgaMaxima.Fabrica;

        public double AcrescimoMaximoPorJuntaCm { get; set; } = FaixaAcrescimoPorJunta.Fabrica;
    }

    public sealed class OpcoesDeOtimizacao
    {
        /// <summary>
        /// Ganho mínimo (em pontos de custo das regras) para desviar da regra de quem passa, avaliado por encontro
        /// (ganho marginal de cada desvio). Fábrica 100, calibrado em plantas de referência: os ganhos observados formam
        /// dois grupos, 30–88 (menos de duas juntas fracas, não vale desviar) e 160–448 (vale); 100 fica no vão entre eles.
        /// Depende dos pesos das regras: se o peso da amarração fraca (50) mudar, recalibrar.
        /// </summary>
        public static readonly FaixaValida FaixaLimiar =
            new(0, 100000, 100, "pontos", "Ganho mínimo para desviar da regra de quem passa.");

        public ModoDeOtimizacao Modo { get; set; } = ModoDeOtimizacao.ComLimiar;

        public double Limiar { get; set; } = FaixaLimiar.Fabrica;
    }

    /// <summary>Ajuste de uma regra de modulação pelo usuário (D10).</summary>
    public sealed class AjusteDeRegra
    {
        public static readonly FaixaValida FaixaPeso =
            new(0, 100000, 1, "", "Multiplicador do custo da regra.");

        public bool Ligada { get; set; } = true;

        public double Peso { get; set; } = FaixaPeso.Fabrica;
    }
}
