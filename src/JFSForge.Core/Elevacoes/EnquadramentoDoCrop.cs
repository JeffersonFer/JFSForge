namespace JFSForge.Core.Elevacoes
{
    /// <summary>Retângulo do crop no plano da vista (X para a direita, Y para cima), nas unidades dos pontos.</summary>
    public readonly record struct RetanguloDaVista(double MinX, double MinY, double MaxX, double MaxY)
    {
        public double Largura => MaxX - MinX;
        public double Altura => MaxY - MinY;
    }

    /// <summary>
    /// Enquadra a elevação: o menor retângulo que contém todos os pontos dos elementos das paredes (já no sistema da
    /// vista), mais as margens. O resultado sai nas mesmas unidades dos pontos e das margens.
    /// </summary>
    public static class EnquadramentoDoCrop
    {
        /// <returns>null se não houver pontos.</returns>
        public static RetanguloDaVista? Enquadrar(
            IEnumerable<(double X, double Y)> pontosNaVista, double margemLateral, double margemSuperior, double margemInferior)
        {
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            var algum = false;

            foreach (var (x, y) in pontosNaVista)
            {
                if (double.IsNaN(x) || double.IsNaN(y) || double.IsInfinity(x) || double.IsInfinity(y))
                    continue;

                algum = true;
                minX = Math.Min(minX, x);
                minY = Math.Min(minY, y);
                maxX = Math.Max(maxX, x);
                maxY = Math.Max(maxY, y);
            }

            if (!algum)
                return null;

            margemLateral = Math.Max(0, margemLateral);
            margemSuperior = Math.Max(0, margemSuperior);
            margemInferior = Math.Max(0, margemInferior);

            return new RetanguloDaVista(minX - margemLateral, minY - margemInferior, maxX + margemLateral, maxY + margemSuperior);
        }

        /// <summary>
        /// Profundidade do recorte distante: até o ponto mais fundo à frente do plano da vista, mais a folga. Pontos atrás
        /// do plano (profundidade ≤ 0) não contam. Nunca menos que o mínimo dado.
        /// </summary>
        public static double ProfundidadeDistante(IEnumerable<double> profundidades, double folga, double minimo)
        {
            var maisFundo = profundidades.Where(profundidade => profundidade > 0 && !double.IsNaN(profundidade))
                .DefaultIfEmpty(0).Max();
            return Math.Max(minimo, maisFundo + folga);
        }
    }
}
