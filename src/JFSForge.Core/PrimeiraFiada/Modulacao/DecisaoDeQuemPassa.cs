using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Nos;

namespace JFSForge.Core.PrimeiraFiada.Modulacao
{
    /// <summary>
    /// Quem passa na 1ª fiada em cada nó, pela regra configurada (D9), quando nenhuma parede do nó tem blocos ainda.
    /// A 2ª fiada inverte (etapa 4). Decisões vindas de blocos existentes e da otimização (D15) entram por cima desta.
    /// </summary>
    public static class DecisaoDeQuemPassa
    {
        /// <summary>Ids das paredes que passam no nó (vazio para ponta livre, continuação e nó irregular).</summary>
        public static IReadOnlySet<string> PorRegra(No no, IReadOnlyDictionary<string, EixoDeParede> paredes, RegrasDeQuemPassa regras)
        {
            switch (no.Tipo)
            {
                case TipoDeNo.L:
                    return Um(EscolherNoL(no, paredes, regras.CantoL, regras.Desempate));

                case TipoDeNo.LObliquo:
                    return Um(EscolherObliquo(no.Paredes.ToList(), paredes, regras.Obliquo, regras.Desempate));

                case TipoDeNo.T:
                case TipoDeNo.TObliquo:
                    return regras.T == RegraDoT.Cabeca
                        ? new HashSet<string>(no.Cabeca)
                        : no.Pe != null ? Um(no.Pe) : new HashSet<string>();

                case TipoDeNo.Cruz:
                case TipoDeNo.CruzObliqua:
                    return EscolherNaCruz(no, paredes, regras);

                default:
                    return new HashSet<string>();
            }
        }

        private static IReadOnlySet<string> Um(string id) => new HashSet<string> { id };

        /// <summary>Quão "deitada" a parede está na planta: |cos| do ângulo com o eixo X.</summary>
        private static double Horizontalidade(EixoDeParede p) => Math.Abs(p.Direcao.X);

        private static string EscolherNoL(No no, IReadOnlyDictionary<string, EixoDeParede> paredes, RegraDoL regra, Desempate desempate)
        {
            var candidatas = no.Paredes.Select(id => paredes[id]).ToList();

            Func<EixoDeParede, double> criterio = regra switch
            {
                RegraDoL.Horizontal => Horizontalidade,
                RegraDoL.Vertical => p => -Horizontalidade(p),
                RegraDoL.MaisLonga => p => p.ComprimentoCm,
                RegraDoL.MaisCurta => p => -p.ComprimentoCm,
                _ => Horizontalidade
            };

            return MaiorComDesempate(candidatas, criterio, desempate).Id;
        }

        private static string EscolherObliquo(List<string> ids, IReadOnlyDictionary<string, EixoDeParede> paredes, RegraDoObliquo regra, Desempate desempate)
        {
            var candidatas = ids.Select(id => paredes[id]).ToList();

            Func<EixoDeParede, double> criterio = regra == RegraDoObliquo.MaisLonga
                ? p => p.ComprimentoCm
                : Horizontalidade;

            return MaiorComDesempate(candidatas, criterio, desempate).Id;
        }

        private static IReadOnlySet<string> EscolherNaCruz(No no, IReadOnlyDictionary<string, EixoDeParede> paredes, RegrasDeQuemPassa regras)
        {
            // Dois pares de braços opostos; cada par é uma "linha" (uma parede que atravessa ou duas que terminam).
            var restantes = no.Bracos.ToList();
            var pares = new List<HashSet<string>>();

            while (restantes.Count >= 2)
            {
                var primeiro = restantes[0];
                var oposto = restantes.Skip(1).OrderBy(x => primeiro.Direcao.Ponto(x.Direcao)).First();
                pares.Add(new HashSet<string> { primeiro.ParedeId, oposto.ParedeId });
                restantes.Remove(primeiro);
                restantes.Remove(oposto);
            }

            if (pares.Count != 2)
                return new HashSet<string>();

            double Horiz(HashSet<string> par) => par.Max(id => Horizontalidade(paredes[id]));
            double Comp(HashSet<string> par) => par.Sum(id => paredes[id].ComprimentoCm);
            long Ordem(HashSet<string> par) => par.Min(id => paredes[id].Ordem);

            var (a, b) = (pares[0], pares[1]);
            double va, vb;

            if (no.Tipo == TipoDeNo.CruzObliqua && regras.Obliquo == RegraDoObliquo.MaisLonga || regras.Cruz == RegraDaCruz.MaisLonga)
            {
                va = Comp(a); vb = Comp(b);
            }
            else if (regras.Cruz == RegraDaCruz.Vertical && no.Tipo == TipoDeNo.Cruz)
            {
                va = -Horiz(a); vb = -Horiz(b);
            }
            else
            {
                va = Horiz(a); vb = Horiz(b);
            }

            if (Math.Abs(va - vb) > 1e-6)
                return va > vb ? a : b;

            var maisAntiga = Ordem(a) <= Ordem(b) ? a : b;
            var maisNova = ReferenceEquals(maisAntiga, a) ? b : a;
            return regras.Desempate == Desempate.MaisAntiga ? maisAntiga : maisNova;
        }

        private static EixoDeParede MaiorComDesempate(List<EixoDeParede> candidatas, Func<EixoDeParede, double> criterio, Desempate desempate)
        {
            var maior = candidatas.Max(criterio);
            var empatadas = candidatas.Where(p => Math.Abs(criterio(p) - maior) <= 1e-6).ToList();

            return desempate == Desempate.MaisAntiga
                ? empatadas.OrderBy(p => p.Ordem).First()
                : empatadas.OrderByDescending(p => p.Ordem).First();
        }
    }
}
