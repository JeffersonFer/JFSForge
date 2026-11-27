using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Nos;

namespace JFSForge.Core.PrimeiraFiada.Modulacao
{
    /// <summary>
    /// Guarda o resultado da modulação de cada segmento durante um planejamento.
    /// A otimização remonta as mesmas linhas muitas vezes; um segmento com a mesma linha de blocos, o mesmo comprimento,
    /// as mesmas pontas e a mesma descrição não é recalculado.
    /// </summary>
    /// <remarks>Vale só para uma configuração: crie um cache novo a cada planejamento.</remarks>
    public sealed class CacheDeModulacao
    {
        private readonly ConfiguracaoPrimeiraFiada configuracao;
        private readonly Dictionary<string, ResultadoDaModulacao> resultadosPorSegmento = new();

        public CacheDeModulacao(ConfiguracaoPrimeiraFiada configuracao)
        {
            this.configuracao = configuracao;
        }

        /// <summary>Quantas vezes o resultado veio do cache (para medir o ganho).</summary>
        public int Reaproveitamentos { get; private set; }

        public int SegmentosCalculados => resultadosPorSegmento.Count;

        public ResultadoDaModulacao Modular(SegmentoDeModulacao segmento)
        {
            var chave = $"{segmento.Linha.Id}|{segmento.ComprimentoCm:F3}|{segmento.PontaInicio}|{segmento.PontaFim}|{segmento.Descricao}";

            if (resultadosPorSegmento.TryGetValue(chave, out var resultadoGuardado))
            {
                Reaproveitamentos++;
                return resultadoGuardado;
            }

            var resultado = AvaliadorDeModulacao.Modular(segmento, configuracao);
            resultadosPorSegmento[chave] = resultado;
            return resultado;
        }
    }

    /// <summary>Decisão de quem passa na 2ª fiada: o inverso da 1ª em cada encontro (D13).</summary>
    public static class InversaoDeQuemPassa
    {
        /// <summary>
        /// No L passa a outra parede; no T troca cabeça por pé; na cruz passa o outro par.
        /// Nós em que ninguém passa (ponta livre, continuação, irregular) continuam sem ninguém.
        /// </summary>
        public static IReadOnlySet<string> NaSegundaFiada(No no, IReadOnlySet<string> quemPassaNaPrimeira)
        {
            if (quemPassaNaPrimeira.Count == 0)
                return new HashSet<string>();

            return new HashSet<string>(no.Paredes.Where(paredeId => !quemPassaNaPrimeira.Contains(paredeId)));
        }
    }
}
