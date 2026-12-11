using System.Text.RegularExpressions;
using JFSForge.Core.PrimeiraFiada.Completar;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>
    /// A janela "Completar fiadas" (React) e o Core falam a mesma língua (D19): o exemplo de desenvolvimento sai do Core e
    /// todo campo que o Core manda existe em tipos.ts.
    /// </summary>
    public class JanelaCompletarFiadasTests
    {
        private static string PastaDaJanela()
        {
            var pasta = new DirectoryInfo(AppContext.BaseDirectory);
            while (pasta != null && !File.Exists(Path.Combine(pasta.FullName, "JFSForge.slnx")))
                pasta = pasta.Parent;

            Assert.NotNull(pasta);
            return Path.Combine(pasta!.FullName, "jfsforge-ui-react", "src", "pages", "CompletarFiadas");
        }

        /// <summary>A mensagem "carregar" que o comando envia, para alturas que mostram todos os casos do card.</summary>
        private static JObject MensagemDeExemplo()
        {
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            var alturas = new Dictionary<string, double>
            {
                ["1136436"] = 280, ["1136438"] = 280,   // fecha com fiadas inteiras
                ["1136437"] = 292,                      // sobra 12: bloco de 11 (BLOCO11)
                ["1136439"] = 289, ["1136440"] = 289,   // sobra 9: bloco de ajuste de 8
                ["1136441"] = 283,                      // sobra 3: pequena demais (seed sem especial, não bate)
            };
            var grupos = AgrupamentoPorAltura.Agrupar(alturas, configuracao, juntaCm: 1);

            // Uma laje atravessando o primeiro grupo, para o exemplo mostrar a seção de interferências.
            var interferenciasPorGrupo = new Dictionary<string, IReadOnlyList<Interferencia>>
            {
                [grupos[0].Id] = new[] { new Interferencia("laje-1", TipoDeInterferencia.Laje, 12, 140, 152, TrechoParcial: true, 240, 500, ModoDeInterferencia.Cortar) },
            };

            var cards = grupos.Select(grupo => CardDeAltura.De(
                grupo, configuracao, juntaCm: 1,
                temAberturas: id => id == "1136436",
                interferenciasPorGrupo.TryGetValue(grupo.Id, out var lista) ? lista : Array.Empty<Interferencia>())).ToList();

            // O primeiro card já foi completado antes (variação gravada): a laje vem com "nascer"; a sugestão era "cortar".
            cards[0] = VariacaoDoCompletar.Aplicar(cards[0], VariacaoDoCompletar.Gravar(cards[0], cards[0].Fiadas,
                new Dictionary<string, ModoDeInterferencia> { ["laje-1"] = ModoDeInterferencia.Nascer }));

            return new JObject
            {
                ["tipo"] = "carregar",
                ["nomeDoProjeto"] = "Exemplo.rvt",
                ["cards"] = JArray.FromObject(cards),
                ["avisos"] = new JArray("Parede 1136301: não tem a 1ª e a 2ª fiada — lance as duas antes. Ignorada."),
                ["autocompletarEmDesenvolvimento"] = true,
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
        public void TiposDoTypeScript_TemTodosOsCamposDoCard()
        {
            var tipos = File.ReadAllText(Path.Combine(PastaDaJanela(), "tipos.ts"));
            var faltando = Nomes(MensagemDeExemplo())
                .Where(nome => !Regex.IsMatch(tipos, $@"\b{Regex.Escape(nome)}\??\s*:"))
                .Distinct()
                .ToList();

            Assert.True(faltando.Count == 0, "Campos que existem no Core e faltam em tipos.ts: " + string.Join(", ", faltando));
        }

        private static IEnumerable<string> Nomes(JToken token) => token switch
        {
            JObject objeto => objeto.Properties().SelectMany(propriedade => Nomes(propriedade.Value).Prepend(propriedade.Name)),
            JArray lista => lista.SelectMany(Nomes),
            _ => Enumerable.Empty<string>(),
        };
    }
}
