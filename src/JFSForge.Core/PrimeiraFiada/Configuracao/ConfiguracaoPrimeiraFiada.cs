using JFSForge.Core.PrimeiraFiada.Catalogo;
using JFSForge.Core.PrimeiraFiada.Linhas;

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
        /// <remarks>
        /// 2: colunas do batente e do vão na tabela de peças (D17). 3: "faceando" separado de "sobra no batente" (19 nunca
        /// inteiro). Gravações anteriores ao 3 recebem as colunas das aberturas de fábrica. 4: linhas identificadas por espessura ×
        /// comprimento ("14" → "14x39", "19" → "19x39"; D22), nas tabelas e no catálogo. 5: 4 e 9 mais raros (D24): quem tinha
        /// os custos de fábrica antigos recebe os novos.
        /// </remarks>
        public const int VersaoAtual = 5;

        public int Versao { get; set; } = VersaoAtual;

        public static readonly FaixaValida FaixaAlturaDaFiada =
            new(10, 40, 20, "cm", "Altura de uma fiada (bloco + junta horizontal): a 2ª fiada fica esta altura acima da base da parede.");

        /// <summary>Altura de uma fiada (bloco de 19 + junta de 1 = 20 cm). Única fonte desse valor no plugin.</summary>
        public double AlturaDaFiadaCm { get; set; } = FaixaAlturaDaFiada.Fabrica;

        public RegrasDeQuemPassa QuemPassa { get; set; } = new();

        public OpcoesForaDoModulo ForaDoModulo { get; set; } = new();

        public OpcoesDeOtimizacao Otimizacao { get; set; } = new();

        public OpcoesDeAberturas Aberturas { get; set; } = new();

        public OpcoesDaSegundaFiada SegundaFiada { get; set; } = new();

        public OpcoesDeCompletarFiadas CompletarFiadas { get; set; } = new();

        public OpcoesDaEdicao Edicao { get; set; } = new();

        public OpcoesDeSubstituicoes Substituicoes { get; set; } = new();

        public Tolerancias Tolerancias { get; set; } = new();

        public CatalogoDeTipos Catalogo { get; set; } = CatalogoDeTipos.Fabrica();

        /// <summary>
        /// Avançado: tabela de peças, pesos e limites de cada linha de blocos (Id da linha → ajustes).
        /// Fábrica = arquivo de cada linha (Linhas/Linha14x39.cs etc.).
        /// </summary>
        public Dictionary<string, AjustesDaLinha> Linhas { get; set; } = AjustesDeFabrica();

        private static Dictionary<string, AjustesDaLinha> AjustesDeFabrica()
            => RegistroDeLinhas.Todas.ToDictionary(linha => linha.Id, AjustesDaLinha.DeFabrica);

        /// <summary>
        /// A linha de blocos para a espessura do núcleo, já com os ajustes desta configuração (tabela, pesos, limites).
        /// Null se nenhuma linha serve para a espessura. É por aqui que os planejadores pegam a linha.
        /// </summary>
        public LinhaDeBlocos? LinhaPorEspessura(double espessuraCm)
        {
            var linhaDeFabrica = RegistroDeLinhas.PorEspessura(espessuraCm, Tolerancias.EspessuraDoNucleoCm);
            if (linhaDeFabrica == null)
                return null;

            if (Linhas == null || !Linhas.TryGetValue(linhaDeFabrica.Id, out var ajustes))
                return linhaDeFabrica;

            return linhaDeFabrica.ComAjustes(new TabelaDeCustoDasPecas(ajustes.Pecas), ajustes.Pesos, ajustes.Limites);
        }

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
            Aberturas ??= new OpcoesDeAberturas();
            SegundaFiada ??= new OpcoesDaSegundaFiada();
            CompletarFiadas ??= new OpcoesDeCompletarFiadas();
            Edicao ??= new OpcoesDaEdicao();
            Tolerancias ??= new Tolerancias();
            Catalogo ??= CatalogoDeTipos.Fabrica();
            Regras ??= new();
            Linhas ??= new();
            RenomearLinhasAntigas(); // sempre: os Ids antigos nunca voltam a existir
            Catalogo.CompletarComFabrica();

            foreach (var linhaDeFabrica in RegistroDeLinhas.Todas)
            {
                if (!Linhas.TryGetValue(linhaDeFabrica.Id, out var ajustes) || ajustes == null)
                    Linhas[linhaDeFabrica.Id] = ajustes = AjustesDaLinha.DeFabrica(linhaDeFabrica);
                else if (Versao < 3)
                    ajustes.CompletarColunasDasAberturas(linhaDeFabrica);
                if (Versao < 5)
                    ajustes.AtualizarCustosDosCompensadores(linhaDeFabrica);
                ajustes.Validar(linhaDeFabrica, correcoes);
            }

            // Já migrada: daqui em diante é do formato atual (senão a migração apagaria ajustes feitos depois na janela).
            if (Versao < VersaoAtual)
                Versao = VersaoAtual;

            AlturaDaFiadaCm = Ajustar(AlturaDaFiadaCm, FaixaAlturaDaFiada, "Altura da fiada", correcoes);
            ForaDoModulo.FolgaMaximaCm = Ajustar(ForaDoModulo.FolgaMaximaCm, OpcoesForaDoModulo.FaixaFolgaMaxima, "Folga máxima na ponta livre", correcoes);
            ForaDoModulo.JuntaMinimaIdealCm = Ajustar(ForaDoModulo.JuntaMinimaIdealCm, OpcoesForaDoModulo.FaixaJuntaMinimaIdeal, "Junta mínima ideal", correcoes);
            ForaDoModulo.JuntaMaximaIdealCm = Ajustar(ForaDoModulo.JuntaMaximaIdealCm, OpcoesForaDoModulo.FaixaJuntaMaximaIdeal, "Junta máxima ideal", correcoes);
            ForaDoModulo.JuntaMinimaAceitaCm = Ajustar(ForaDoModulo.JuntaMinimaAceitaCm, OpcoesForaDoModulo.FaixaJuntaMinimaAceita, "Junta mínima aceita", correcoes);
            ForaDoModulo.JuntaMaximaAceitaCm = Ajustar(ForaDoModulo.JuntaMaximaAceitaCm, OpcoesForaDoModulo.FaixaJuntaMaximaAceita, "Junta máxima aceita", correcoes);
            Otimizacao.Limiar = Ajustar(Otimizacao.Limiar, OpcoesDeOtimizacao.FaixaLimiar, "Limiar da otimização", correcoes);
            CompletarFiadas.AlturaDoBlocoEspecialCm = Ajustar(CompletarFiadas.AlturaDoBlocoEspecialCm, OpcoesDeCompletarFiadas.FaixaBlocoEspecial, "Bloco especial", correcoes);
            CompletarFiadas.MenorBlocoEspecialCm = Ajustar(CompletarFiadas.MenorBlocoEspecialCm, OpcoesDeCompletarFiadas.FaixaMenorBloco, "Menor bloco de ajuste", correcoes);
            Edicao.PausaNaEdicaoDeNosSegundos = Ajustar(Edicao.PausaNaEdicaoDeNosSegundos, OpcoesDaEdicao.FaixaPausaNaEdicaoDeNos, "Pausa na edição de nós", correcoes);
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

        /// <summary>Ids das linhas antes do formato 4 (só a espessura) → Id atual (espessura × comprimento).</summary>
        private static readonly IReadOnlyDictionary<string, string> IdsAntigosDasLinhas = new Dictionary<string, string>
        {
            ["14"] = Linha14x39.Id,
            ["19"] = Linha19x39.Id,
        };

        /// <summary>
        /// Formato 4 (D22): o que foi gravado (ou colado sem versão) com o Id antigo passa para o Id novo, por cima do de fábrica que a leitura já
        /// pôs lá (a leitura parte da fábrica e preenche por cima, então as duas chaves aparecem).
        /// </summary>
        private void RenomearLinhasAntigas()
        {
            foreach (var (idAntigo, idNovo) in IdsAntigosDasLinhas)
            {
                if (Linhas.Remove(idAntigo, out var ajustes) && ajustes != null)
                    Linhas[idNovo] = ajustes;

                if (Catalogo.Tipos != null && Catalogo.Tipos.Remove(idAntigo, out var tipos) && tipos != null)
                    Catalogo.Tipos[idNovo] = tipos;
            }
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

        public static readonly FaixaValida FaixaJuntaMinimaIdeal =
            new(0.1, 1, 0.5, "cm", "Menor junta considerada normal ao distribuir a diferença nas juntas.");

        public static readonly FaixaValida FaixaJuntaMaximaIdeal =
            new(1, 3, 2, "cm", "Maior junta considerada normal ao distribuir a diferença nas juntas.");

        public static readonly FaixaValida FaixaJuntaMinimaAceita =
            new(0.1, 1, 0.3, "cm", "Menor junta aceita em último caso (abaixo disso o trecho não é lançado).");

        public static readonly FaixaValida FaixaJuntaMaximaAceita =
            new(1, 6, 4, "cm", "Maior junta aceita em último caso (acima disso o trecho não é lançado).");

        /// <summary>
        /// Padrão combinado com o usuário: nunca deixar o trecho sem bloco — a diferença vai para as juntas, para mais ou
        /// para menos, de preferência entre <see cref="JuntaMinimaIdealCm"/> e <see cref="JuntaMaximaIdealCm"/>.
        /// </summary>
        public ComportamentoForaDoModulo Comportamento { get; set; } = ComportamentoForaDoModulo.DistribuirNasJuntas;

        public double FolgaMaximaCm { get; set; } = FaixaFolgaMaxima.Fabrica;

        public double JuntaMinimaIdealCm { get; set; } = FaixaJuntaMinimaIdeal.Fabrica;

        public double JuntaMaximaIdealCm { get; set; } = FaixaJuntaMaximaIdeal.Fabrica;

        public double JuntaMinimaAceitaCm { get; set; } = FaixaJuntaMinimaAceita.Fabrica;

        public double JuntaMaximaAceitaCm { get; set; } = FaixaJuntaMaximaAceita.Fabrica;

        /// <summary>A junta está na faixa ideal.</summary>
        public bool JuntaNaFaixaIdeal(double juntaRealCm)
            => juntaRealCm >= JuntaMinimaIdealCm - 1e-9 && juntaRealCm <= JuntaMaximaIdealCm + 1e-9;

        /// <summary>A junta está dentro dos limites aceitos (último caso).</summary>
        public bool JuntaAceita(double juntaRealCm)
            => juntaRealCm >= JuntaMinimaAceitaCm - 1e-9 && juntaRealCm <= JuntaMaximaAceitaCm + 1e-9;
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

    /// <summary>
    /// Revisão de substituições de peças após lançar/editar (Fase 5): pares vizinhos 34+19 → 54 e 39+19 → 54+4, revisados
    /// caso a caso com zoom. Ligada por padrão; o usuário pode desligar.
    /// </summary>
    public sealed class OpcoesDeSubstituicoes
    {
        /// <summary>Ligada: ao fim do lançamento/edição, se houver casos, pergunta se quer revisar e dá zoom caso a caso.</summary>
        public bool Revisar { get; set; } = true;
    }

    /// <summary>Completar fiadas até o topo da parede (D19).</summary>
    public sealed class OpcoesDeCompletarFiadas
    {
        public static readonly FaixaValida FaixaBlocoEspecial =
            new(1, 19, 11, "cm", "Altura do bloco especial da indústria (parâmetro BLOCO11 no template).");

        public static readonly FaixaValida FaixaMenorBloco =
            new(1, 19, 5, "cm", "Menor bloco de ajuste no topo; sobra menor fica sem bloco (erro no card).");

        /// <summary>Sobra que dá exatamente este bloco: os blocos da fiada recebem BLOCO11 = sim.</summary>
        public double AlturaDoBlocoEspecialCm { get; set; } = FaixaBlocoEspecial.Fabrica;

        /// <summary>Bloco de ajuste menor que isto não é lançado: o topo fica sem bloco e o card mostra o erro.</summary>
        public double MenorBlocoEspecialCm { get; set; } = FaixaMenorBloco.Fabrica;

        /// <summary>
        /// Ligada: a sobra de 11 cm usa o bloco especial da indústria (BLOCO11 = sim). Desligada (projetos sem esse bloco):
        /// não existe bloco de 11 — toda sobra, inclusive 11 cm, vira bloco cortado (SP_H_*), e a janela esconde a opção.
        /// </summary>
        public bool ConsiderarBlocoDe11 { get; set; } = true;

        /// <summary>
        /// Autocompletar (docs/autocompletar.md): ligado, toda vez que a 1ª/2ª fiada de uma parede muda, o completar roda
        /// sozinho nela se as fiadas batem (detector sem alerta). Desligado por padrão; liga no rodapé da janela do Completar.
        /// </summary>
        public bool Autocompletar { get; set; }
    }

    /// <summary>Opções da edição das fiadas (hoje, só a pausa da Edição de nós).</summary>
    public sealed class OpcoesDaEdicao
    {
        public static readonly FaixaValida FaixaPausaNaEdicaoDeNos =
            new(0, 10, 0.1, "s", "Edição de nós: quanto tempo a vista fica parada em cada nó, antes e depois de inverter (0 = sem pausa).");

        /// <summary>Edição de nós (D23): pausa em cada nó para o usuário ver a troca; 0 = sem pausa.</summary>
        public double PausaNaEdicaoDeNosSegundos { get; set; } = FaixaPausaNaEdicaoDeNos.Fabrica;
    }

    /// <summary>Para que lado a 2ª fiada é defasada (D18): o algoritmo testa os dois e fica com o melhor.</summary>
    public enum DirecaoDaDefasagem
    {
        /// <summary>Cada trecho entre nós escolhe o seu lado (economiza peças especiais).</summary>
        PorTrecho,

        /// <summary>Um lado só para a parede inteira (a linha de modulação toda), como se faz à mão.</summary>
        ParedeInteira
    }

    /// <summary>2ª fiada (D18).</summary>
    public sealed class OpcoesDaSegundaFiada
    {
        public DirecaoDaDefasagem Direcao { get; set; } = DirecaoDaDefasagem.PorTrecho;
    }

    /// <summary>Portas e janelas na modulação das fiadas 1 e 2 (D17).</summary>
    public sealed class OpcoesDeAberturas
    {
        /// <summary>
        /// Considerar portas e janelas na modulação (D17). Desligada, os vãos não chegam aos trechos e o lançamento é o de
        /// uma parede sem aberturas (o compatibilizador recorta depois do mesmo jeito). Padrão: ligada.
        /// </summary>
        public bool ConsiderarNaModulacao { get; set; } = true;

        /// <summary>
        /// Puxar compensadores também para baixo das janelas (não só para dentro das portas): as fiadas ímpares repetem a 1ª
        /// até a altura da janela, onde o recorte os faz sumir. Embaixo da janela eles continuam visíveis.
        /// </summary>
        public bool CompensadoresSobJanelas { get; set; } = true;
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
