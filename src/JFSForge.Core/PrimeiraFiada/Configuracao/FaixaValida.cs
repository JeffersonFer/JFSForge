namespace JFSForge.Core.PrimeiraFiada.Configuracao
{
    /// <summary>
    /// Faixa aceita para um parâmetro numérico da configuração, com o valor de fábrica.
    /// Valores fora da faixa são trazidos para o limite mais próximo na validação.
    /// </summary>
    public sealed class FaixaValida
    {
        public double Minimo { get; }
        public double Maximo { get; }
        public double Fabrica { get; }
        public string Unidade { get; }
        public string Descricao { get; }

        public FaixaValida(double minimo, double maximo, double fabrica, string unidade, string descricao)
        {
            if (minimo > maximo)
                throw new ArgumentException("Mínimo maior que o máximo.");

            if (fabrica < minimo || fabrica > maximo)
                throw new ArgumentException($"Valor de fábrica {fabrica} fora da faixa [{minimo}, {maximo}].");

            Minimo = minimo;
            Maximo = maximo;
            Fabrica = fabrica;
            Unidade = unidade;
            Descricao = descricao;
        }

        public bool Contem(double valor) => !double.IsNaN(valor) && valor >= Minimo && valor <= Maximo;

        /// <summary>Traz o valor para dentro da faixa. NaN volta ao valor de fábrica.</summary>
        public double Ajustar(double valor)
        {
            if (double.IsNaN(valor))
                return Fabrica;

            return Math.Min(Maximo, Math.Max(Minimo, valor));
        }
    }
}
