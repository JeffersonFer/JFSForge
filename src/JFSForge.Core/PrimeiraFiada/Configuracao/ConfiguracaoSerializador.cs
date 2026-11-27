using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace JFSForge.Core.PrimeiraFiada.Configuracao
{
    /// <summary>Resultado da leitura de uma configuração gravada.</summary>
    public sealed class LeituraDeConfiguracao
    {
        public ConfiguracaoPrimeiraFiada Configuracao { get; }

        /// <summary>Correções e avisos da leitura (valores fora da faixa, versão mais nova, JSON inválido...).</summary>
        public IReadOnlyList<string> Avisos { get; }

        public LeituraDeConfiguracao(ConfiguracaoPrimeiraFiada configuracao, IReadOnlyList<string> avisos)
        {
            Configuracao = configuracao;
            Avisos = avisos;
        }
    }

    /// <summary>
    /// Converte a configuração para JSON e de volta. Não sabe onde a configuração é guardada
    /// (projeto ou arquivo do usuário): isso é responsabilidade da camada Revit.
    /// </summary>
    public static class ConfiguracaoSerializador
    {
        private static JsonSerializerSettings Opcoes() => new()
        {
            Formatting = Formatting.Indented,
            Converters = { new StringEnumConverter() },
            MissingMemberHandling = MissingMemberHandling.Ignore,
            NullValueHandling = NullValueHandling.Ignore,
            ObjectCreationHandling = ObjectCreationHandling.Auto,
        };

        public static string ParaJson(ConfiguracaoPrimeiraFiada configuracao)
        {
            configuracao.Versao = ConfiguracaoPrimeiraFiada.VersaoAtual;
            return JsonConvert.SerializeObject(configuracao, Opcoes());
        }

        /// <summary>
        /// Lê o JSON por cima do padrão de fábrica: opções ausentes no JSON (ex.: criadas numa versão mais nova do plugin)
        /// ficam com o valor de fábrica. Nunca lança exceção: JSON inválido devolve o padrão de fábrica com aviso.
        /// </summary>
        public static LeituraDeConfiguracao DeJson(string? json)
        {
            var avisos = new List<string>();
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();

            if (string.IsNullOrWhiteSpace(json))
                return new LeituraDeConfiguracao(configuracao, avisos);

            try
            {
                JsonConvert.PopulateObject(json, configuracao, Opcoes());
            }
            catch (JsonException ex)
            {
                avisos.Add($"Configuração gravada inválida; usado o padrão de fábrica. ({ex.Message})");
                return new LeituraDeConfiguracao(ConfiguracaoPrimeiraFiada.Fabrica(), avisos);
            }

            if (configuracao.Versao > ConfiguracaoPrimeiraFiada.VersaoAtual)
            {
                avisos.Add($"Configuração gravada por uma versão mais nova do plugin (formato {configuracao.Versao}); " +
                           "opções desconhecidas foram ignoradas.");
            }

            avisos.AddRange(configuracao.Validar());

            return new LeituraDeConfiguracao(configuracao, avisos);
        }
    }
}
