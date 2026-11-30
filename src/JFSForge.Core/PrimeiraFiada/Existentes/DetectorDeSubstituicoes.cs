using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Nos;

namespace JFSForge.Core.PrimeiraFiada.Existentes
{
    /// <summary>Par de peças vizinhas que vale uma troca (Fase 5).</summary>
    public enum TipoDeSubstituicao
    {
        /// <summary>34 + 19 encostados viram um 54.</summary>
        TrintaQuatroMaisDezenove,

        /// <summary>39 + 19 encostados viram 54 + 4 (o 54 no lugar do 39).</summary>
        TrintaNoveMaisDezenove,
    }

    /// <summary>Um caso de substituição achado no modelo: os dois blocos vizinhos e o tipo da troca.</summary>
    public sealed class CasoDeSubstituicao
    {
        public TipoDeSubstituicao Tipo { get; }

        /// <summary>O bloco maior do par (o 34 ou o 39) — onde fica o 54.</summary>
        public BlocoExistente Maior { get; }

        /// <summary>O bloco de 19 do par — onde, no caso 39+19, fica o 4.</summary>
        public BlocoExistente Dezenove { get; }

        public CasoDeSubstituicao(TipoDeSubstituicao tipo, BlocoExistente maior, BlocoExistente dezenove)
        {
            Tipo = tipo;
            Maior = maior;
            Dezenove = dezenove;
        }
    }

    /// <summary>
    /// Varre os blocos de uma fiada (lidos do modelo) e acha os pares vizinhos que valem uma troca (Fase 5): 34+19 → 54 e
    /// 39+19 → 54+4. Puro e desacoplado: recebe os blocos e devolve os casos; quem lê do Revit e quem troca ficam de fora.
    /// </summary>
    public static class DetectorDeSubstituicoes
    {
        /// <summary>Folga da junta aceita entre dois blocos para dizer que estão encostados (junta ~1 cm + tolerância).</summary>
        private const double FolgaDaJuntaCm = 2.5;

        public static List<CasoDeSubstituicao> Detectar(IEnumerable<BlocoExistente> blocos,
            IReadOnlyDictionary<string, EixoDeParede> paredes, Tolerancias tolerancias)
        {
            var casos = new List<CasoDeSubstituicao>();

            foreach (var blocosDaParede in BlocoExistente.PorParede(blocos, paredes, tolerancias).Values)
            {
                if (blocosDaParede.Count < 2)
                    continue;

                var direcao = blocosDaParede[0].Direcao;
                var ordenados = blocosDaParede.OrderBy(bloco => bloco.Centro.Ponto(direcao)).ToList();

                for (var indice = 0; indice + 1 < ordenados.Count; indice++)
                {
                    var anterior = ordenados[indice];
                    var proximo = ordenados[indice + 1];

                    // Encostados: a folga entre eles (distância dos centros menos as meias larguras) é ~ junta.
                    var folga = (proximo.Centro - anterior.Centro).Ponto(direcao) - (anterior.ComprimentoCm + proximo.ComprimentoCm) / 2;
                    if (folga < -0.5 || folga > FolgaDaJuntaCm)
                        continue;

                    var caso = Classificar(anterior, proximo);
                    if (caso != null)
                        casos.Add(caso);
                }
            }

            return casos;
        }

        private static CasoDeSubstituicao? Classificar(BlocoExistente a, BlocoExistente b)
        {
            var ca = (int)Math.Round(a.ComprimentoCm);
            var cb = (int)Math.Round(b.ComprimentoCm);

            if (EhPar(ca, cb, maior: 34, menor: 19, out var aEhOMaior))
                return new CasoDeSubstituicao(TipoDeSubstituicao.TrintaQuatroMaisDezenove, aEhOMaior ? a : b, aEhOMaior ? b : a);

            if (EhPar(ca, cb, maior: 39, menor: 19, out var aEhO39))
                return new CasoDeSubstituicao(TipoDeSubstituicao.TrintaNoveMaisDezenove, aEhO39 ? a : b, aEhO39 ? b : a);

            return null;
        }

        /// <summary>O par (ca, cb) é {maior, menor}? Em <paramref name="aEhOMaior"/> diz se o primeiro é o bloco maior.</summary>
        private static bool EhPar(int ca, int cb, int maior, int menor, out bool aEhOMaior)
        {
            if (ca == maior && cb == menor) { aEhOMaior = true; return true; }
            if (ca == menor && cb == maior) { aEhOMaior = false; return true; }
            aEhOMaior = false;
            return false;
        }
    }
}
