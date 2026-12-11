namespace JFSForge.Core.PrimeiraFiada.Modulacao
{
    /// <summary>
    /// Para que lado cada peça é lançada. O bloco é inserido pelo centro e girado pelo ângulo da linha, então o +X da família
    /// aponta para o fim da linha e a esquerda da família (−X) para o início.
    /// Regras do bloco de 34 (10/12/2026):
    /// - num nó ou numa ponta livre, a esquerda da família aponta sempre para o nó / a ponta;
    /// - num batente é o inverso: a direita da família aponta para o batente;
    /// - se ele toca um nó e um batente, vale o nó.
    /// </summary>
    public static class OrientacaoDasPecas
    {
        /// <summary>Comprimento do bloco que tem lado certo no nó e no batente.</summary>
        public const double ComprimentoDoBlocoDe34Cm = 34;

        /// <summary>
        /// De que lado da peça fica o nó ou a ponta livre que ela toca: −1 no início da linha, +1 no fim, 0 se ela não é
        /// a primeira nem a última peça do seu trecho. Se ela toca os dois, vale o início.
        /// </summary>
        public static int LadoDoNo(FiadaModulada fiada, PecaNaLinha peca)
        {
            var trecho = TrechoDa(fiada, peca);
            if (trecho == null)
                return 0;

            var doTrecho = fiada.Pecas
                .Where(outra => outra.CentroNaLinhaCm > trecho.InicioNaLinhaCm && outra.CentroNaLinhaCm < trecho.FimNaLinhaCm)
                .OrderBy(outra => outra.InicioNaLinhaCm)
                .ToList();

            if (ReferenceEquals(doTrecho[0], peca) && trecho.Segmento.PontaInicio != TipoDePonta.Batente)
                return -1;
            if (ReferenceEquals(doTrecho[^1], peca) && trecho.Segmento.PontaFim != TipoDePonta.Batente)
                return +1;
            return 0;
        }

        /// <summary>
        /// De que lado da peça fica o batente de porta ou janela que ela toca (a face dela na linha do batente, com a junta):
        /// −1 no início da linha, +1 no fim, 0 se não toca nenhum. Se toca dois, vale o do fim.
        /// </summary>
        public static int LadoDoBatente(FiadaModulada fiada, PecaNaLinha peca)
        {
            var trecho = TrechoDa(fiada, peca);
            if (trecho == null)
                return 0;

            var tolerancia = trecho.Segmento.Linha.JuntaCm + 0.5;
            var batentes = trecho.Segmento.Vaos
                .SelectMany(vao => new[] { vao.InicioCm, vao.FimCm })
                .Select(batente => trecho.InicioNaLinhaCm + batente)
                .ToList();

            if (batentes.Any(batente => Math.Abs(peca.FimNaLinhaCm - batente) <= tolerancia))
                return +1;
            if (batentes.Any(batente => Math.Abs(peca.InicioNaLinhaCm - batente) <= tolerancia))
                return -1;
            return 0;
        }

        /// <summary>Se o bloco precisa de meia volta (180°) além do ângulo da linha.</summary>
        public static bool MeiaVolta(FiadaModulada fiada, PecaNaLinha peca)
        {
            if (Math.Abs(peca.Peca.ComprimentoCm - ComprimentoDoBlocoDe34Cm) >= 0.01)
                return false;

            var no = LadoDoNo(fiada, peca);
            if (no != 0)
                return no > 0;           // esquerda para o nó: nó no fim → meia volta

            return LadoDoBatente(fiada, peca) < 0;   // direita para o batente: batente no início → meia volta
        }

        private static SegmentoPosicionado? TrechoDa(FiadaModulada fiada, PecaNaLinha peca)
            => fiada.Entrada.Segmentos.FirstOrDefault(posicionado =>
                peca.CentroNaLinhaCm > posicionado.InicioNaLinhaCm && peca.CentroNaLinhaCm < posicionado.FimNaLinhaCm);
    }
}
