namespace JFSForge.Core.PrimeiraFiada.Regras.Amarracao
{
    // As três regras olham a mesma coisa (distância entre cada junta de cima e a junta de baixo mais próxima) em faixas
    // diferentes; ficam juntas para as faixas serem lidas lado a lado. Faixas e pesos: Linhas.PesosDaLinha.

    /// <summary>Junta a prumo: junta de cima a menos de <see cref="Linhas.PesosDaLinha.JuntaAPrumoAteCm"/> de uma junta de baixo.</summary>
    public sealed class JuntaAPrumo : IRegraDeAmarracao
    {
        public string Id => "junta-a-prumo";
        public string Nome => "Junta a prumo";
        public string Descricao => "Junta da fiada de cima quase alinhada com uma junta da fiada de baixo (junta vertical contínua).";
        public double PesoDeFabrica => 1;

        public ResultadoDeRegra Avaliar(ContextoDeAmarracao contexto)
        {
            var pesos = contexto.Pesos;
            var quantidade = contexto.SobreposicoesDasJuntasDeCima().Count(distancia => distancia < pesos.JuntaAPrumoAteCm);
            return ResultadoDeRegra.Custar(quantidade * pesos.JuntaAPrumo, quantidade > 0 ? $"{quantidade} junta(s) a prumo" : null);
        }
    }

    /// <summary>
    /// Amarração fraca: junta de cima entre <see cref="Linhas.PesosDaLinha.JuntaAPrumoAteCm"/> e
    /// <see cref="Linhas.PesosDaLinha.AmarracaoFracaAteCm"/> de uma junta de baixo.
    /// </summary>
    public sealed class AmarracaoFraca : IRegraDeAmarracao
    {
        public string Id => "amarracao-fraca";
        public string Nome => "Amarração fraca";
        public string Descricao => "Junta da fiada de cima pouco afastada (por padrão 3 a 15 cm) de uma junta da fiada de baixo.";
        public double PesoDeFabrica => 1;

        public ResultadoDeRegra Avaliar(ContextoDeAmarracao contexto)
        {
            var pesos = contexto.Pesos;
            var quantidade = contexto.SobreposicoesDasJuntasDeCima()
                .Count(distancia => distancia >= pesos.JuntaAPrumoAteCm && distancia < pesos.AmarracaoFracaAteCm);

            return ResultadoDeRegra.Custar(quantidade * pesos.AmarracaoFraca, quantidade > 0 ? $"{quantidade} junta(s) com amarração fraca" : null);
        }
    }

    /// <summary>
    /// Amarração menor que meio bloco: junta de cima entre <see cref="Linhas.PesosDaLinha.AmarracaoFracaAteCm"/> e meio
    /// módulo (menos 0,5 cm) de uma junta de baixo.
    /// </summary>
    public sealed class AmarracaoMenorQueMeioBloco : IRegraDeAmarracao
    {
        public string Id => "amarracao-menor-que-meio-bloco";
        public string Nome => "Amarração menor que meio bloco";
        public string Descricao => "Junta da fiada de cima entre a amarração fraca e meio módulo de uma junta da fiada de baixo.";
        public double PesoDeFabrica => 1;

        public ResultadoDeRegra Avaliar(ContextoDeAmarracao contexto)
        {
            var pesos = contexto.Pesos;
            var meioModuloMenosTolerancia = contexto.Blocos.ModuloCm / 2.0 - 0.5;
            var quantidade = contexto.SobreposicoesDasJuntasDeCima()
                .Count(distancia => distancia >= pesos.AmarracaoFracaAteCm && distancia < meioModuloMenosTolerancia);

            return ResultadoDeRegra.Custar(quantidade * pesos.AmarracaoMenorQueMeioBloco,
                quantidade > 0 ? $"{quantidade} junta(s) com amarração menor que meio bloco" : null);
        }
    }
}
