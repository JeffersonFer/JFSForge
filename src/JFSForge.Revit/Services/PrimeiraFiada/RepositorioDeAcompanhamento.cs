using System.Text.Json;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;
using JFSForge.Core.PrimeiraFiada.Acompanhamento;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>
    /// Leitura e gravação do histórico de acompanhamento (janela "Acompanhar") no projeto, em Extensible Storage
    /// (um DataStorage próprio, esquema próprio), como o <see cref="RepositorioDeConfiguracao"/>. Viaja com o .rvt.
    /// </summary>
    internal static class RepositorioDeAcompanhamento
    {
        /// <summary>GUID fixo do esquema. NUNCA mudar: é como o Revit acha o histórico gravado nos projetos.</summary>
        private static readonly Guid GuidDoEsquema = new("A2C7D18E-3F4B-4C5D-9E6F-7A8B9C0D1E2F");

        private const string NomeDoEsquema = "JFSForgeAcompanhamentoDeBlocos";
        private const string CampoDoJson = "Json";

        private static readonly JsonSerializerOptions Opcoes = new() { WriteIndented = false };

        public static HistoricoDeAcompanhamento Carregar(Document documento)
        {
            var json = JsonDoProjeto(documento);
            if (string.IsNullOrWhiteSpace(json))
                return new HistoricoDeAcompanhamento();

            try
            {
                return JsonSerializer.Deserialize<HistoricoDeAcompanhamento>(json!, Opcoes) ?? new HistoricoDeAcompanhamento();
            }
            catch (JsonException)
            {
                return new HistoricoDeAcompanhamento();
            }
        }

        /// <summary>Grava o histórico no projeto (abre a própria transação).</summary>
        public static void Salvar(Document documento, HistoricoDeAcompanhamento historico)
        {
            var json = JsonSerializer.Serialize(historico, Opcoes);

            using var transacao = new Transaction(documento, "Salvar acompanhamento de blocos");
            transacao.Start();

            var esquema = Esquema();
            var elementoDeDados = ElementoDeDados(documento, esquema) ?? DataStorage.Create(documento);
            var entidade = new Entity(esquema);
            entidade.Set(CampoDoJson, json);
            elementoDeDados.SetEntity(entidade);

            transacao.Commit();
        }

        private static string? JsonDoProjeto(Document documento)
        {
            var esquema = Schema.Lookup(GuidDoEsquema);
            if (esquema == null)
                return null;

            var entidade = ElementoDeDados(documento, esquema)?.GetEntity(esquema);
            return entidade != null && entidade.IsValid() ? entidade.Get<string>(CampoDoJson) : null;
        }

        private static DataStorage? ElementoDeDados(Document documento, Schema esquema)
            => new FilteredElementCollector(documento)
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
            construtor.SetDocumentation("Histórico de acompanhamento de blocos do JFS Forge (JSON).");
            construtor.AddSimpleField(CampoDoJson, typeof(string));
            return construtor.Finish();
        }
    }
}
