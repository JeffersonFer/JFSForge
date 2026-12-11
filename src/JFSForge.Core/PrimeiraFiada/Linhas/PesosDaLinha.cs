namespace JFSForge.Core.PrimeiraFiada.Linhas
{
    /// <summary>
    /// Pesos das regras que NÃO dependem de uma peça específica (o que depende da peça está em <see cref="CustoDaPeca"/>).
    /// Cada linha de blocos tem os seus, no arquivo da linha, junto da tabela de peças: a escala de custos inteira fica
    /// num lugar só.
    /// </summary>
    public sealed record PesosDaLinha
    {
        // ── Modulação de cada trecho ────────────────────────────────────────────────────

        /// <summary>Custo de cada peça usada (menos peças = menos juntas e mão de obra). Desempata soluções equivalentes.</summary>
        public double PorPecaUsada { get; init; } = 1;

        /// <summary>Custo de cada centímetro de folga na ponta livre (só na opção "folga na ponta livre").</summary>
        public double PorCentimetroDeFolga { get; init; } = 4;

        /// <summary>
        /// Custo de cada batente de porta ou janela fora da regra (D17): peça proibida faceando o batente (4, 9) ou sobra
        /// do recorte que não vira 19, 34 ou 39. Não elimina (o trecho nunca fica sem bloco), mas fica bem acima das outras
        /// preferências e gera aviso.
        /// </summary>
        public double PecaRuimNoBatente { get; init; } = 500;

        /// <summary>
        /// Em trecho com vão: cada junta à vista alterada longe dos batentes (D17). O ajuste deve ficar na junta ao lado da
        /// peça do batente. Fábrica 10 (como um compensador de 4): espalhar o ajuste só compensa se evitar coisa pior.
        /// </summary>
        public double JuntaAlteradaLongeDoBatente { get; init; } = 10;

        // ── Juntas variáveis (trecho fora do módulo) ────────────────────────────────────

        /// <summary>Custo de cada centímetro somado ou tirado das juntas para fechar um trecho fora do módulo.</summary>
        public double PorCentimetroDeJuntaVariavel { get; init; } = 10;

        /// <summary>Custo de cada junta fora da faixa ideal da configuração (0,5 a 2 cm) — só se não houver outro jeito.</summary>
        public double JuntaForaDaFaixaIdeal { get; init; } = 300;

        // ── Amarração entre a 1ª fiada e a 2ª prevista ──────────────────────────────────

        /// <summary>Junta de cima a menos de <see cref="JuntaAPrumoAteCm"/> de uma junta de baixo: junta vertical contínua.</summary>
        public double JuntaAPrumo { get; init; } = 10000;

        /// <summary>Distância entre juntas abaixo da qual a junta é considerada a prumo.</summary>
        public double JuntaAPrumoAteCm { get; init; } = 3;

        /// <summary>Junta de cima entre <see cref="JuntaAPrumoAteCm"/> e <see cref="AmarracaoFracaAteCm"/> de uma junta de baixo.</summary>
        public double AmarracaoFraca { get; init; } = 50;

        /// <summary>Distância entre juntas abaixo da qual a amarração é fraca.</summary>
        public double AmarracaoFracaAteCm { get; init; } = 15;

        /// <summary>Junta de cima entre <see cref="AmarracaoFracaAteCm"/> e meio módulo de uma junta de baixo.</summary>
        public double AmarracaoMenorQueMeioBloco { get; init; } = 5;
    }

    /// <summary>
    /// Limites do gerador de candidatos: controlam quantas combinações são testadas. Limite baixo demais pode deixar de fora
    /// a única solução de um trecho (já aconteceu: parede curta entre T e L sem 2ª fiada); alto demais deixa o cálculo lento.
    /// </summary>
    public sealed record LimitesDoGerador
    {
        /// <summary>Peças especiais (não inteiras) num trecho, sem contar as peças que fazem a quina.</summary>
        public int EspeciaisPorTrecho { get; init; } = 4;

        /// <summary>Peças especiais no meio do trecho (centradas, com um inteiro entre elas).</summary>
        public int EspeciaisNoMeio { get; init; } = 2;

        /// <summary>
        /// Defasagem da 2ª fiada (D18): quanto a 2ª é a 1ª deslocada ao longo da parede, para um lado ou para o outro.
        /// Meio bloco: 20 cm nas famílias de módulo 40. Família nova, valor novo.
        /// </summary>
        public double DefasagemDaSegundaFiadaCm { get; init; } = 20;

        /// <summary>
        /// Quanto a peça de T (54) pode sair do centro do T, para longe de um trecho vizinho que ficaria vazio (nenhuma peça
        /// cabe), até caber uma peça (o mínimo que fecha). Regra do usuário, caso raro (PAR17, 10/12/2026). 20 cm no 54:
        /// ele ainda cobre a parede do T inteira (54 = 20 + 14 + 20). 0 = o 54 sempre centrado.
        /// </summary>
        public double DeslocamentoMaximoDaPecaDeTCm { get; init; } = 20;
    }
}
