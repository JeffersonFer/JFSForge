namespace JFSForge.Core.ArmadorDeParedes
{
    /// <summary>
    /// Ponta livre de uma barra (sem transpasse), em cm. O que ela soma ao comprimento total além do trecho:
    /// acréscimo (dentro de COMPA/COMPB, na dobra de encontro) + dobra − cobrimento.
    /// </summary>
    public readonly record struct PontaLivre(double AcrescimoCm, double CobrimentoCm, double DobraCm)
    {
        public double SobraCm => AcrescimoCm + DobraCm - CobrimentoCm;
    }

    /// <summary>
    /// Uma barra do trecho, em cm ao longo do trecho (0 = ponta A, do lado −Hand). Início/fim são o trecho que ela cobre
    /// (as famílias encostam uma na outra; o transpasse é parâmetro). Ponto = inserção da família, com COMPA/COMPB
    /// medidos dele; ele fica no meio da barra (comprimento A = comprimento B).
    /// </summary>
    public readonly record struct BarraDoTrecho(
        int Indice, double InicioCm, double FimCm, bool TranspasseA, bool TranspasseB,
        double PontoCm, double CompACm, double CompBCm, double ComprimentoTotalCm);

    /// <summary>
    /// Divide o aço de um trecho em barras de até o comprimento máximo comercial, com transpasse nas emendas:
    /// a primeira sai da ponta A com o máximo (contando dobra e transpasse), as do meio têm transpasse nas duas pontas
    /// e o máximo, e a última fica com o que sobra. Se a última sair mais curta que o mínimo, a anterior encolhe para
    /// ela chegar ao mínimo. Toda barra tem o ponto de inserção no meio (A = B).
    /// </summary>
    public static class DivisorDeBarras
    {
        private const double Folga = 1e-6;

        /// <summary>Trecho geométrico mais curto que uma barra pode cobrir (cm).</summary>
        private const double TrechoMinimoCm = 1;

        /// <param name="comprimentoCm">Trecho a armar (o que as famílias cobrem, sem dobras nem transpasses).</param>
        /// <param name="pontaA">Ponta inicial (lado −Hand).</param>
        /// <param name="pontaB">Ponta final (lado +Hand).</param>
        /// <param name="transpasseCm">Quanto cada barra avança depois da emenda (a sobreposição é o dobro).</param>
        /// <param name="maximoCm">Comprimento total máximo de uma barra (dobras e transpasses incluídos).</param>
        /// <param name="minimoCm">Comprimento total mínimo da última barra de um trecho emendado.</param>
        public static IReadOnlyList<BarraDoTrecho> Dividir(
            double comprimentoCm, PontaLivre pontaA, PontaLivre pontaB, double transpasseCm, double maximoCm, double minimoCm)
        {
            var trechos = Trechos(comprimentoCm, pontaA.SobraCm, pontaB.SobraCm, transpasseCm, maximoCm, minimoCm);

            var barras = new List<BarraDoTrecho>(trechos.Count);
            double inicio = 0;
            for (int i = 0; i < trechos.Count; i++)
            {
                double fim = inicio + trechos[i];
                bool transpasseA = i > 0;
                bool transpasseB = i < trechos.Count - 1;

                // Comprimento A = COMPA + (transpasse ou −cobrimento); idem B. O acréscimo da dobra fica dentro do COMP.
                double acrescimoA = transpasseA ? 0 : pontaA.AcrescimoCm;
                double acrescimoB = transpasseB ? 0 : pontaB.AcrescimoCm;
                double alemA = transpasseA ? transpasseCm : -pontaA.CobrimentoCm;
                double alemB = transpasseB ? transpasseCm : -pontaB.CobrimentoCm;

                double ponto = (inicio + fim + acrescimoB + alemB - acrescimoA - alemA) / 2;
                double compA = ponto - inicio + acrescimoA;
                double compB = fim - ponto + acrescimoB;
                double total = compA + alemA + compB + alemB
                    + (transpasseA ? 0 : pontaA.DobraCm) + (transpasseB ? 0 : pontaB.DobraCm);

                barras.Add(new BarraDoTrecho(i, inicio, fim, transpasseA, transpasseB, ponto, compA, compB, total));
                inicio = fim;
            }

            return barras;
        }

        /// <summary>Comprimento total do trecho numa barra só.</summary>
        public static double ComprimentoSemEmenda(double comprimentoCm, PontaLivre pontaA, PontaLivre pontaB) =>
            comprimentoCm + pontaA.SobraCm + pontaB.SobraCm;

        /// <summary>True se dá para emendar com estes valores (a barra do meio precisa ter trecho).</summary>
        public static bool PodeEmendar(double transpasseCm, double maximoCm) => maximoCm - 2 * transpasseCm >= TrechoMinimoCm;

        private static List<double> Trechos(double comprimento, double sobraA, double sobraB, double transpasse, double maximo, double minimo)
        {
            if (comprimento + sobraA + sobraB <= maximo + Folga || !PodeEmendar(transpasse, maximo))
                return new List<double> { comprimento };

            double primeiro = maximo - sobraA - transpasse;
            if (primeiro < TrechoMinimoCm)
                return new List<double> { comprimento };

            var trechos = new List<double> { primeiro };
            double resto = comprimento - primeiro;
            double doMeio = maximo - 2 * transpasse;

            while (resto + transpasse + sobraB > maximo + Folga)
            {
                trechos.Add(doMeio);
                resto -= doMeio;
            }

            // Última curta demais: a anterior cede o que falta (nunca abaixo do trecho mínimo).
            double ultimaMinima = Math.Max(minimo - transpasse - sobraB, TrechoMinimoCm);
            if (resto < ultimaMinima)
            {
                double falta = Math.Min(ultimaMinima - resto, trechos[^1] - TrechoMinimoCm);
                trechos[^1] -= falta;
                resto += falta;
            }

            trechos.Add(resto);
            return trechos;
        }
    }
}
