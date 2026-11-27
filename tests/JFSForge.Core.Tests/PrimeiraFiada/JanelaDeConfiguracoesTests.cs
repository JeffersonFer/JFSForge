using System.Text.RegularExpressions;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>
    /// Mantém a janela React (jfsforge-ui-react/src/pages/ConfiguracoesPrimeiraFiada) em dia com o Core:
    /// o exemplo usado fora do Revit e os tipos do TypeScript, que são escritos à mão.
    /// </summary>
    public class JanelaDeConfiguracoesTests
    {
        private static string PastaDaJanela()
        {
            var pasta = new DirectoryInfo(AppContext.BaseDirectory);
            while (pasta != null && !File.Exists(Path.Combine(pasta.FullName, "JFSForge.slnx")))
                pasta = pasta.Parent;

            Assert.NotNull(pasta);
            return Path.Combine(pasta!.FullName, "jfsforge-ui-react", "src", "pages", "ConfiguracoesPrimeiraFiada");
        }

        /// <summary>A mesma mensagem "carregar" que o comando Configurar envia, com a configuração de fábrica.</summary>
        private static JObject MensagemDeExemplo()
        {
            var configuracao = JObject.Parse(ConfiguracaoSerializador.ParaJson(ConfiguracaoPrimeiraFiada.Fabrica()));
            return new JObject
            {
                ["tipo"] = "carregar",
                ["configuracao"] = configuracao,
                ["fabrica"] = configuracao.DeepClone(),
                ["origem"] = "Fabrica",
                ["temNoProjeto"] = false,
                ["temMeuPadrao"] = false,
                ["nomeDoProjeto"] = "Exemplo.rvt",
                ["metadados"] = JObject.FromObject(CamposDaConfiguracao.Metadados()),
                ["avisos"] = new JArray(),
            };
        }

        [Fact]
        public void ExemploDeDesenvolvimento_EstaAtualizado()
        {
            var caminho = Path.Combine(PastaDaJanela(), "exemploDeDesenvolvimento.json");
            var esperado = MensagemDeExemplo().ToString(Formatting.Indented).Replace("\r\n", "\n");
            var atual = File.Exists(caminho) ? File.ReadAllText(caminho).Replace("\r\n", "\n") : "";

            if (atual != esperado)
            {
                File.WriteAllText(caminho, esperado);
                Assert.Fail("O exemplo da janela estava desatualizado e foi regenerado. Confira e faça o commit de exemploDeDesenvolvimento.json.");
            }
        }

        [Fact]
        public void TiposDoTypeScript_TemTodosOsCamposDaConfiguracao()
        {
            var tipos = File.ReadAllText(Path.Combine(PastaDaJanela(), "tipos.ts"));
            var faltando = NomesDosCampos(MensagemDeExemplo())
                .Where(nome => !Regex.IsMatch(tipos, $@"\b{Regex.Escape(nome)}\??\s*:"))
                .Distinct()
                .OrderBy(nome => nome)
                .ToList();

            Assert.True(faltando.Count == 0, "Campos que existem no Core e faltam em tipos.ts: " + string.Join(", ", faltando));
        }

        /// <summary>Nomes de propriedades do JSON, sem as chaves de dicionário (ids de linha, comprimentos, ids de regra, caminhos).</summary>
        private static IEnumerable<string> NomesDosCampos(JToken token)
        {
            if (token is JObject objeto)
            {
                foreach (var propriedade in objeto.Properties())
                {
                    var ehDicionario = propriedade.Name is "Tipos" or "Linhas" or "Pecas" or "Regras" or "Campos"
                                                        or "CamposDaPeca" or "CamposDosPesos" or "CamposDosLimites";
                    yield return propriedade.Name;

                    // Catálogo: linha → (comprimento → nome do tipo); nada abaixo dele é nome de campo.
                    if (propriedade.Name == "Tipos")
                        continue;

                    var filhos = ehDicionario && propriedade.Value is JObject dicionario
                        ? dicionario.Properties().Select(item => item.Value)
                        : new[] { propriedade.Value };

                    foreach (var filho in filhos)
                    foreach (var nome in NomesDosCampos(filho))
                        yield return nome;
                }
            }
            else if (token is JArray lista)
            {
                foreach (var item in lista)
                foreach (var nome in NomesDosCampos(item))
                    yield return nome;
            }
        }
    }
}
