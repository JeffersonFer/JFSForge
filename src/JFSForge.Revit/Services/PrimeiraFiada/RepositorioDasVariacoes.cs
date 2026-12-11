using System.Text.Json;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;
using JFSForge.Core.PrimeiraFiada.Completar;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>
    /// Variações do Completar (docs/completar-variacoes.md) gravadas no projeto: um JSON num DataStorage próprio.
    /// Falha ao ler ou gravar nunca derruba o Completar: só deixa o card com a sugestão do motor.
    /// </summary>
    internal static class RepositorioDasVariacoes
    {
        /// <summary>GUID fixo do esquema. NUNCA mudar: é como o Revit acha os dados gravados nos projetos.</summary>
        private static readonly Guid GuidDoEsquema = new("A41D7C3E-58F2-4B96-8E0D-2C61B9F4A753");

        private const string NomeDoEsquema = "JFSForgeVariacoesDoCompletar";
        private const string CampoDoJson = "Json";

        public static DadosDasVariacoes Carregar(Document documento)
        {
            var esquema = Schema.Lookup(GuidDoEsquema);
            var entidade = esquema == null ? null : ElementoDeDados(documento, esquema)?.GetEntity(esquema);
            if (entidade == null || !entidade.IsValid())
                return new DadosDasVariacoes();
            try
            {
                return JsonSerializer.Deserialize<DadosDasVariacoes>(entidade.Get<string>(CampoDoJson)) ?? new DadosDasVariacoes();
            }
            catch (JsonException)
            {
                return new DadosDasVariacoes();
            }
        }

        /// <summary>Grava (ou troca) as variações dadas. Precisa de transação aberta.</summary>
        public static void Gravar(Document documento, IReadOnlyDictionary<string, VariacaoGravada> variacoes)
        {
            if (variacoes.Count == 0)
                return;
            try
            {
                var dados = Carregar(documento);
                foreach (var (chave, variacao) in variacoes)
                    dados.Variacoes[chave] = variacao;
                var esquema = Esquema();
                var elementoDeDados = ElementoDeDados(documento, esquema) ?? DataStorage.Create(documento);
                var entidade = new Entity(esquema);
                entidade.Set(CampoDoJson, JsonSerializer.Serialize(dados));
                elementoDeDados.SetEntity(entidade);
            }
            catch (Exception)
            {
                // Sem gravação desta vez: na próxima o card vem com a sugestão do motor.
            }
        }

        private static DataStorage? ElementoDeDados(Document documento, Schema esquema) =>
            new FilteredElementCollector(documento)
                .OfClass(typeof(DataStorage))
                .Cast<DataStorage>()
                .FirstOrDefault(elemento => elemento.GetEntity(esquema).IsValid());

        private static Schema Esquema()
        {
            var existente = Schema.Lookup(GuidDoEsquema);
            if (existente != null)
                return existente;

            var construtor = new SchemaBuilder(GuidDoEsquema);
            construtor.SetSchemaName(NomeDoEsquema);
            construtor.SetReadAccessLevel(AccessLevel.Public);
            construtor.SetWriteAccessLevel(AccessLevel.Public);
            construtor.SetDocumentation("JFS Forge: pilha e cortar/nascer escolhidos no Completar, por variação de parede.");
            construtor.AddSimpleField(CampoDoJson, typeof(string));
            return construtor.Finish();
        }
    }
}
