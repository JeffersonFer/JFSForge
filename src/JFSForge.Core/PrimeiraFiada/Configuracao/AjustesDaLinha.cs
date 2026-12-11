using JFSForge.Core.PrimeiraFiada.Linhas;

namespace JFSForge.Core.PrimeiraFiada.Configuracao
{
    /// <summary>
    /// Ajustes avançados de uma linha de blocos, editáveis na janela de configurações: tabela de peças, pesos e limites.
    /// O padrão de fábrica é o que está no arquivo da linha (ex.: <see cref="Linha14x39"/>); a configuração guarda uma cópia.
    /// </summary>
    public sealed class AjustesDaLinha
    {
        // Faixas válidas (uma fonte só: a validação abaixo e a janela de configurações usam estas).
        // O valor "fábrica" de cada FaixaValida aqui é só o mínimo — o de fábrica real varia por peça e vem do arquivo da linha.

        public static readonly FaixaValida FaixaCusto = new(0, 1_000_000, 0, "pts", "Custo (0 = desejado).");
        public static readonly FaixaValida FaixaMaximoPorTrecho = new(0, 6, 0, "", "Quantas dessas peças cabem num trecho.");
        public static readonly FaixaValida FaixaEspeciaisPorTrecho = new(1, 6, 1, "", "Peças especiais por trecho, sem contar as da quina.");
        public static readonly FaixaValida FaixaEspeciaisNoMeio = new(0, 3, 0, "", "Peças especiais no meio do trecho.");
        public static readonly FaixaValida FaixaDefasagem = new(1, 39, 20, "cm", "Quanto a 2ª fiada é a 1ª deslocada ao longo da parede (meio bloco).");
        public static readonly FaixaValida FaixaDeslocamentoDaPecaDeT = new(0, 20, 20, "cm", "Quanto o 54 pode sair do centro do T para não deixar um trecho vazio (0 = sempre centrado).");
        public static readonly FaixaValida FaixaDistanciaEntreJuntas = new(0, 40, 0, "cm", "Distância entre juntas de fiadas vizinhas.");

        /// <summary>Comprimento da peça (cm) → custo por lugar e cuidados.</summary>
        public Dictionary<int, CustoDaPeca> Pecas { get; set; } = new();

        public PesosDaLinha Pesos { get; set; } = new();

        public LimitesDoGerador Limites { get; set; } = new();

        /// <summary>Cópia dos valores de fábrica da linha (nunca a própria instância de fábrica, que é compartilhada).</summary>
        public static AjustesDaLinha DeFabrica(LinhaDeBlocos linha) => new()
        {
            Pecas = linha.CustoDasPecas.Copiar(),
            Pesos = linha.Pesos with { },
            Limites = linha.Limites with { },
        };

        /// <summary>Traz os valores para faixas que fazem sentido e completa peças ausentes com a fábrica.</summary>
        /// <summary>
        /// Configuração gravada antes do formato 3 não tem (ou tem a versão antiga d)as colunas do batente e do vão: elas vêm
        /// da fábrica, sem mexer no resto da tabela do usuário.
        /// </summary>
        public void CompletarColunasDasAberturas(LinhaDeBlocos linhaDeFabrica)
        {
            if (Pecas == null)
                return;

            foreach (var (comprimento, custoDeFabrica) in linhaDeFabrica.CustoDasPecas.Copiar())
                if (Pecas.TryGetValue(comprimento, out var custo) && custo != null)
                    Pecas[comprimento] = custo with { NoBatente = custoDeFabrica.NoBatente, SobraNoBatente = custoDeFabrica.SobraNoBatente, NoVao = custoDeFabrica.NoVao };
        }

        /// <summary>Custos de fábrica do 4 e do 9 antes do formato 5 (D24): (no trecho, no vão).</summary>
        private static readonly IReadOnlyDictionary<int, (double noTrecho, double noVao)> CustosAntigosDosCompensadores =
            new Dictionary<int, (double, double)> { [4] = (10, 5), [9] = (30, 10) };

        /// <summary>
        /// Formato 5 (D24): 4 e 9 ficaram mais raros. Custo ainda igual ao de fábrica antigo passa para o novo; custo que o
        /// usuário mudou fica.
        /// </summary>
        public void AtualizarCustosDosCompensadores(LinhaDeBlocos linhaDeFabrica)
        {
            if (Pecas == null)
                return;

            foreach (var (comprimento, (noTrechoAntigo, noVaoAntigo)) in CustosAntigosDosCompensadores)
            {
                if (linhaDeFabrica.PorComprimento(comprimento) == null || !Pecas.TryGetValue(comprimento, out var custo) || custo == null)
                    continue;

                var novo = linhaDeFabrica.CustoDasPecas.Da(comprimento);

                Pecas[comprimento] = custo with
                {
                    NoTrecho = custo.NoTrecho == noTrechoAntigo ? novo.NoTrecho : custo.NoTrecho,
                    NoVao = custo.NoVao == noVaoAntigo ? novo.NoVao : custo.NoVao,
                };
            }
        }

        public void Validar(LinhaDeBlocos linhaDeFabrica, List<string> correcoes)
        {
            Pecas ??= new();
            Pesos ??= linhaDeFabrica.Pesos with { };
            Limites ??= linhaDeFabrica.Limites with { };

            foreach (var (comprimento, custoDeFabrica) in linhaDeFabrica.CustoDasPecas.Copiar())
            {
                if (!Pecas.TryGetValue(comprimento, out var custo) || custo == null)
                {
                    Pecas[comprimento] = custoDeFabrica;
                    continue;
                }

                var corrigido = custo with
                {
                    NoTrecho = FaixaCusto.Ajustar(custo.NoTrecho),
                    NaQuina = custo.NaQuina is { } naQuina ? FaixaCusto.Ajustar(naQuina) : null,
                    NaPontaLivre = custo.NaPontaLivre is { } naPontaLivre ? FaixaCusto.Ajustar(naPontaLivre) : null,
                    NoBatente = custo.NoBatente is { } noBatente ? FaixaCusto.Ajustar(noBatente) : null,
                    SobraNoBatente = custo.SobraNoBatente is { } sobraNoBatente ? FaixaCusto.Ajustar(sobraNoBatente) : null,
                    NoVao = FaixaCusto.Ajustar(custo.NoVao),
                    ForaDoMeioDaParede = FaixaCusto.Ajustar(custo.ForaDoMeioDaParede),
                    AoLadoDo54 = FaixaCusto.Ajustar(custo.AoLadoDo54),
                    EncostadaNaQuina = FaixaCusto.Ajustar(custo.EncostadaNaQuina),
                    MaximoPorTrecho = (int)FaixaMaximoPorTrecho.Ajustar(custo.MaximoPorTrecho),
                    // O inteiro nunca é desligado (D22): sem ele não há modulação.
                    UsarEntreOsNos = custo.UsarEntreOsNos || linhaDeFabrica.PorComprimento(comprimento)?.Cumpre(PapelPeca.Inteiro) == true,
                    UsarNasPontasSoltas = custo.UsarNasPontasSoltas || linhaDeFabrica.PorComprimento(comprimento)?.Cumpre(PapelPeca.Inteiro) == true,
                };

                if (corrigido != custo)
                {
                    correcoes.Add($"Linha {linhaDeFabrica.Id}, peça {comprimento}: valores negativos ou fora da faixa foram corrigidos.");
                    Pecas[comprimento] = corrigido;
                }
            }

            var pesosCorrigidos = Pesos with
            {
                PorPecaUsada = FaixaCusto.Ajustar(Pesos.PorPecaUsada),
                PorCentimetroDeFolga = FaixaCusto.Ajustar(Pesos.PorCentimetroDeFolga),
                PorCentimetroDeJuntaVariavel = FaixaCusto.Ajustar(Pesos.PorCentimetroDeJuntaVariavel),
                JuntaForaDaFaixaIdeal = FaixaCusto.Ajustar(Pesos.JuntaForaDaFaixaIdeal),
                JuntaAPrumo = FaixaCusto.Ajustar(Pesos.JuntaAPrumo),
                JuntaAPrumoAteCm = FaixaDistanciaEntreJuntas.Ajustar(Pesos.JuntaAPrumoAteCm),
                AmarracaoFraca = FaixaCusto.Ajustar(Pesos.AmarracaoFraca),
                AmarracaoFracaAteCm = FaixaDistanciaEntreJuntas.Ajustar(Pesos.AmarracaoFracaAteCm),
                AmarracaoMenorQueMeioBloco = FaixaCusto.Ajustar(Pesos.AmarracaoMenorQueMeioBloco),
                PecaRuimNoBatente = FaixaCusto.Ajustar(Pesos.PecaRuimNoBatente),
                JuntaAlteradaLongeDoBatente = FaixaCusto.Ajustar(Pesos.JuntaAlteradaLongeDoBatente),
            };
            if (pesosCorrigidos != Pesos)
            {
                correcoes.Add($"Linha {linhaDeFabrica.Id}: pesos fora da faixa foram corrigidos.");
                Pesos = pesosCorrigidos;
            }

            var limitesCorrigidos = Limites with
            {
                EspeciaisPorTrecho = (int)FaixaEspeciaisPorTrecho.Ajustar(Limites.EspeciaisPorTrecho),
                EspeciaisNoMeio = (int)FaixaEspeciaisNoMeio.Ajustar(Limites.EspeciaisNoMeio),
                DefasagemDaSegundaFiadaCm = FaixaDefasagem.Ajustar(Limites.DefasagemDaSegundaFiadaCm),
                DeslocamentoMaximoDaPecaDeTCm = FaixaDeslocamentoDaPecaDeT.Ajustar(Limites.DeslocamentoMaximoDaPecaDeTCm),
            };
            if (limitesCorrigidos != Limites)
            {
                correcoes.Add($"Linha {linhaDeFabrica.Id}: limites do gerador fora da faixa foram corrigidos.");
                Limites = limitesCorrigidos;
            }
        }
    }
}
