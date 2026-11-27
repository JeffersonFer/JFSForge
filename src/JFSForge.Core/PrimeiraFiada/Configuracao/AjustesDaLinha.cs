using JFSForge.Core.PrimeiraFiada.Linhas;

namespace JFSForge.Core.PrimeiraFiada.Configuracao
{
    /// <summary>
    /// Ajustes avançados de uma linha de blocos, editáveis na janela de configurações: tabela de peças, pesos e limites.
    /// O padrão de fábrica é o que está no arquivo da linha (ex.: <see cref="Linha14"/>); a configuração guarda uma cópia.
    /// </summary>
    public sealed class AjustesDaLinha
    {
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
                    NoTrecho = Math.Max(0, custo.NoTrecho),
                    NaQuina = custo.NaQuina is { } naQuina ? Math.Max(0, naQuina) : null,
                    NaPontaLivre = custo.NaPontaLivre is { } naPontaLivre ? Math.Max(0, naPontaLivre) : null,
                    ForaDoMeioDaParede = Math.Max(0, custo.ForaDoMeioDaParede),
                    AoLadoDo54 = Math.Max(0, custo.AoLadoDo54),
                    EncostadaNaQuina = Math.Max(0, custo.EncostadaNaQuina),
                    MaximoPorTrecho = Math.Clamp(custo.MaximoPorTrecho, 0, 6),
                };

                if (corrigido != custo)
                {
                    correcoes.Add($"Linha {linhaDeFabrica.Id}, peça {comprimento}: valores negativos ou fora da faixa foram corrigidos.");
                    Pecas[comprimento] = corrigido;
                }
            }

            var limitesCorrigidos = Limites with
            {
                EspeciaisPorTrecho = Math.Clamp(Limites.EspeciaisPorTrecho, 1, 6),
                EspeciaisNoMeio = Math.Clamp(Limites.EspeciaisNoMeio, 0, 3),
            };
            if (limitesCorrigidos != Limites)
            {
                correcoes.Add($"Linha {linhaDeFabrica.Id}: limites do gerador fora da faixa foram corrigidos.");
                Limites = limitesCorrigidos;
            }
        }
    }
}
