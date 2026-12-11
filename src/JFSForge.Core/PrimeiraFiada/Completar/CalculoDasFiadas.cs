using JFSForge.Core.PrimeiraFiada.Configuracao;

namespace JFSForge.Core.PrimeiraFiada.Completar
{
    /// <summary>A fiada de ajuste no alto da parede (D19): a altura do bloco (sem a junta) e se ele é o bloco de 11 da indústria.</summary>
    public sealed record FiadaEspecial(double AlturaDoBlocoCm, bool EhBlocoDe11);

    /// <summary>Uma fiada a lançar: número (1 = a de baixo), cota da base acima da base da parede, padrão copiado e se é a especial.</summary>
    public sealed record FiadaPlanejada(int Numero, double BaseCm, int PadraoCopiado, FiadaEspecial? Especial);

    /// <summary>
    /// Quantas fiadas cabem numa parede (D19): as inteiras (altura da fiada da configuração) e a sobra, que vira uma fiada
    /// especial de bloco = sobra − junta. As fiadas alternam sempre o padrão da 1ª (ímpares) e da 2ª (pares).
    /// </summary>
    public sealed class CalculoDasFiadas
    {
        /// <summary>Sobra menor que isto é só arredondamento: a parede fecha com fiadas inteiras.</summary>
        private const double SobraDesprezivelCm = 0.5;

        /// <summary>Diferença aceita para reconhecer o bloco de 11 (arredondamentos do desenho).</summary>
        private const double ToleranciaDoBlocoDe11Cm = 0.1;

        public double AlturaDaParedeCm { get; }
        public double AlturaDaFiadaCm { get; }

        /// <summary>Fiadas de altura normal que cabem (contando a 1ª e a 2ª).</summary>
        public int FiadasInteiras { get; }

        /// <summary>O que sobra acima das fiadas inteiras.</summary>
        public double SobraCm { get; }

        /// <summary>A fiada de ajuste, quando a sobra dá um bloco; null se a parede fecha com fiadas inteiras ou se a sobra não dá bloco.</summary>
        public FiadaEspecial? Especial { get; }

        /// <summary>Por que a sobra fica sem bloco (pequena demais), para mostrar como erro; null se não há problema.</summary>
        public string? Problema { get; }

        /// <summary>Total de fiadas lançadas: as inteiras e a especial, se houver.</summary>
        public int TotalDeFiadas => FiadasInteiras + (Especial != null ? 1 : 0);

        /// <summary>Em quais fiadas a especial pode entrar: só acima da 2ª (a 1ª e a 2ª já estão no modelo).</summary>
        public IReadOnlyList<int> PosicoesDaEspecial => Especial == null || TotalDeFiadas < 3
            ? Array.Empty<int>()
            : Enumerable.Range(3, TotalDeFiadas - 2).ToList();

        /// <summary>Posição sugerida para a especial: a última fiada (topo da parede).</summary>
        public int? PosicaoSugerida => PosicoesDaEspecial.Count > 0 ? TotalDeFiadas : null;

        private CalculoDasFiadas(double alturaDaParedeCm, double alturaDaFiadaCm, int fiadasInteiras, double sobraCm, FiadaEspecial? especial, string? problema)
        {
            AlturaDaParedeCm = alturaDaParedeCm;
            AlturaDaFiadaCm = alturaDaFiadaCm;
            FiadasInteiras = fiadasInteiras;
            SobraCm = sobraCm;
            Especial = especial;
            Problema = problema;
        }

        /// <param name="juntaCm">Junta horizontal (a mesma da linha de blocos).</param>
        public static CalculoDasFiadas Calcular(double alturaDaParedeCm, ConfiguracaoPrimeiraFiada configuracao, double juntaCm)
        {
            var alturaDaFiada = configuracao.AlturaDaFiadaCm;
            var opcoes = configuracao.CompletarFiadas;

            var inteiras = (int)Math.Floor((alturaDaParedeCm + SobraDesprezivelCm) / alturaDaFiada);
            var sobra = Math.Max(0, alturaDaParedeCm - inteiras * alturaDaFiada);

            if (sobra < SobraDesprezivelCm)
                return new CalculoDasFiadas(alturaDaParedeCm, alturaDaFiada, inteiras, sobra, null, null);

            var alturaDoBloco = sobra - juntaCm;
            if (alturaDoBloco < opcoes.MenorBlocoEspecialCm - 1e-9)
            {
                var problema = $"Sobram {sobra:0.#} cm: o bloco teria {Math.Max(alturaDoBloco, 0):0.#} cm, menos que o mínimo de " +
                               $"{opcoes.MenorBlocoEspecialCm:0.#} cm. O topo fica sem bloco.";
                return new CalculoDasFiadas(alturaDaParedeCm, alturaDaFiada, inteiras, sobra, null, problema);
            }

            // Sem o bloco de 11 (config), mesmo uma sobra de 11 cm vira bloco cortado.
            var ehBlocoDe11 = opcoes.ConsiderarBlocoDe11 && Math.Abs(alturaDoBloco - opcoes.AlturaDoBlocoEspecialCm) <= ToleranciaDoBlocoDe11Cm;
            return new CalculoDasFiadas(alturaDaParedeCm, alturaDaFiada, inteiras, sobra, new FiadaEspecial(alturaDoBloco, ehBlocoDe11), null);
        }

        /// <summary>
        /// As fiadas da parede, de baixo para cima, com a especial na posição escolhida (null = sem especial). A altura da
        /// especial é o bloco + junta; as de cima dela sobem por essa altura.
        /// </summary>
        public IReadOnlyList<FiadaPlanejada> Fiadas(int? posicaoDaEspecial)
        {
            var temEspecial = Especial != null && posicaoDaEspecial is { } posicao && PosicoesDaEspecial.Contains(posicao);
            var total = temEspecial ? TotalDeFiadas : FiadasInteiras;
            var fiadas = new List<FiadaPlanejada>(total);
            var baseDaFiada = 0.0;

            for (var numero = 1; numero <= total; numero++)
            {
                var especial = temEspecial && numero == posicaoDaEspecial ? Especial : null;
                fiadas.Add(new FiadaPlanejada(numero, baseDaFiada, PadraoCopiado: numero % 2 == 1 ? 1 : 2, especial));
                baseDaFiada += especial != null ? SobraCm : AlturaDaFiadaCm; // a especial ocupa a sobra (bloco + junta)
            }

            return fiadas;
        }
    }

    /// <summary>Paredes de mesma altura juntas (um card na tela, D19).</summary>
    public sealed record GrupoDeAltura(string Id, double AlturaCm, IReadOnlyList<string> Paredes, CalculoDasFiadas Calculo);

    public static class AgrupamentoPorAltura
    {
        /// <summary>Diferença de altura que ainda conta como a mesma parede (arredondamentos).</summary>
        private const double ToleranciaCm = 0.1;

        /// <param name="alturas">Parede → altura (cm, da base ao topo).</param>
        public static IReadOnlyList<GrupoDeAltura> Agrupar(IReadOnlyDictionary<string, double> alturas, ConfiguracaoPrimeiraFiada configuracao, double juntaCm)
        {
            var grupos = new List<(double altura, List<string> paredes)>();

            foreach (var (parede, altura) in alturas.OrderBy(item => item.Value))
            {
                var grupo = grupos.FirstOrDefault(existente => Math.Abs(existente.altura - altura) <= ToleranciaCm);
                if (grupo.paredes == null)
                    grupos.Add((altura, new List<string> { parede }));
                else
                    grupo.paredes.Add(parede);
            }

            return grupos
                .Select((grupo, indice) => new GrupoDeAltura($"grupo-{indice + 1}", grupo.altura, grupo.paredes,
                                                            CalculoDasFiadas.Calcular(grupo.altura, configuracao, juntaCm)))
                .ToList();
        }
    }
}
