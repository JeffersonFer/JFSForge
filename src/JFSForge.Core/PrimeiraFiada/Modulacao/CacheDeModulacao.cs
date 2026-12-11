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

        /// <summary>O que identifica um segmento para o cache (a descrição entra porque vai nos avisos).</summary>
        public static string ChaveDo(SegmentoDeModulacao segmento, bool comDescricao = true)
            => $"{segmento.Linha.Id}|{segmento.ComprimentoCm:F3}|{segmento.PontaInicio}|{segmento.PontaFim}|{segmento.NoDoInicio}|{segmento.NoDoFim}|" +
               $"{(comDescricao ? segmento.Descricao : "")}|{segmento.NumeroDaFiada}|{string.Join(",", segmento.Vaos.Select(vao => vao.Chave))}";

        /// <summary>Trechos da 2ª fiada já defasados (D18), pela chave que <see cref="EscolhaDaSegundaDefasada"/> monta.</summary>
        internal Dictionary<string, ResultadoDaModulacao?> TrechosDaSegundaDefasada { get; } = new();

        /// <summary>
        /// Zona (segmento pequeno do <see cref="PreenchedorDeZonas"/>): a chave não leva a descrição, então a mesma zona serve
        /// para qualquer trecho.
        /// </summary>
        public ResultadoDaModulacao ModularZona(SegmentoDeModulacao zona, bool acertarBatentes)
        {
            var chave = $"zona|{acertarBatentes}|{ChaveDo(zona, comDescricao: false)}";
            if (resultadosPorSegmento.TryGetValue(chave, out var guardado))
            {
                Reaproveitamentos++;
                return guardado;
            }

            var resultado = AvaliadorDeModulacao.Modular(zona, configuracao, acertarBatentes);
            resultadosPorSegmento[chave] = resultado;
            return resultado;
        }

        public ResultadoDaModulacao Modular(SegmentoDeModulacao segmento)
        {
            var chave = ChaveDo(segmento);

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
}
