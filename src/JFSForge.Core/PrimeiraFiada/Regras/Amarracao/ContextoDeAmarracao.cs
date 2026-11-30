using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Linhas;

namespace JFSForge.Core.PrimeiraFiada.Regras.Amarracao
{
    /// <summary>Tudo o que uma regra de amarração pode consultar: as juntas de duas fiadas sobrepostas numa mesma linha.</summary>
    public sealed class ContextoDeAmarracao
    {
        public LinhaDeBlocos Blocos { get; }

        /// <summary>Posição do centro de cada junta da fiada de baixo, na coordenada da linha (cm).</summary>
        public IReadOnlyList<double> JuntasDaFiadaDeBaixo { get; }

        /// <summary>Posição do centro de cada junta da fiada de cima, na coordenada da linha (cm).</summary>
        public IReadOnlyList<double> JuntasDaFiadaDeCima { get; }

        public ConfiguracaoPrimeiraFiada Configuracao { get; }

        /// <summary>Pesos e distâncias da amarração, da linha de blocos.</summary>
        public PesosDaLinha Pesos => Blocos.Pesos;

        public ContextoDeAmarracao(LinhaDeBlocos blocos, IReadOnlyList<double> juntasDaFiadaDeBaixo,
                                   IReadOnlyList<double> juntasDaFiadaDeCima, ConfiguracaoPrimeiraFiada configuracao)
        {
            Blocos = blocos;
            JuntasDaFiadaDeBaixo = juntasDaFiadaDeBaixo;
            JuntasDaFiadaDeCima = juntasDaFiadaDeCima;
            Configuracao = configuracao;
        }

        /// <summary>Para cada junta de cima, a distância até a junta de baixo mais próxima (infinito se não houver juntas embaixo).</summary>
        public IEnumerable<double> SobreposicoesDasJuntasDeCima()
        {
            foreach (var juntaDeCima in JuntasDaFiadaDeCima)
            {
                yield return JuntasDaFiadaDeBaixo.Count == 0
                    ? double.PositiveInfinity
                    : JuntasDaFiadaDeBaixo.Min(juntaDeBaixo => Math.Abs(juntaDeBaixo - juntaDeCima));
            }
        }
    }
}
