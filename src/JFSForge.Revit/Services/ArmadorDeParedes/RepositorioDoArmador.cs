using System.Text.Json;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;

namespace JFSForge.Revit.Services.ArmadorDeParedes
{
    /// <summary>
    /// Guarda no projeto (Extensible Storage, num DataStorage) o estado da janela do Armador (configurações e casos).
    /// Viaja com o .rvt e acompanha o desfazer do Revit.
    /// </summary>
    internal static class RepositorioDoArmador
    {
        /// <summary>GUID fixo do esquema. NUNCA mudar: é como o Revit acha os dados gravados nos projetos.</summary>
        private static readonly Guid GuidDoEsquema = new("A3D7C2E1-58B4-4F96-9C0D-1E2F3A4B5C6D");

        private const string NomeDoEsquema = "JFSForgeArmadorDeParedes";
        private const string CampoDoJson = "Json";

        public static DadosDoArmador Carregar(Document documento)
        {
            var esquema = Schema.Lookup(GuidDoEsquema);
            if (esquema == null)
                return new DadosDoArmador();

            var entidade = ElementoDeDados(documento, esquema)?.GetEntity(esquema);
            if (entidade == null || !entidade.IsValid())
                return new DadosDoArmador();

            try
            {
                return JsonSerializer.Deserialize<DadosDoArmador>(entidade.Get<string>(CampoDoJson)) ?? new DadosDoArmador();
            }
            catch (JsonException)
            {
                return new DadosDoArmador();
            }
        }

        /// <summary>Comentário de tipo das paredes nas configurações gravadas ("Estrutural" se não houver).</summary>
        public static string ComentarioDasParedes(DadosDoArmador dados)
        {
            const string Padrao = "Estrutural";
            if (string.IsNullOrWhiteSpace(dados.EstadoDaJanela))
                return Padrao;

            try
            {
                using var estado = JsonDocument.Parse(dados.EstadoDaJanela);
                return estado.RootElement.TryGetProperty("config", out var config)
                    && config.TryGetProperty("comentarioParedes", out var comentario)
                    && comentario.GetString() is { Length: > 0 } texto
                    ? texto.Trim()
                    : Padrao;
            }
            catch (JsonException)
            {
                return Padrao;
            }
        }

        /// <summary>Grava no projeto (abre a própria transação; dentro de um TransactionGroup, entra no mesmo desfazer).</summary>
        public static void Salvar(Document documento, DadosDoArmador dados)
        {
            using var transacao = new Transaction(documento, "Armador de Paredes · salvar estado");
            transacao.Start();

            var esquema = Esquema();
            var elementoDeDados = ElementoDeDados(documento, esquema) ?? DataStorage.Create(documento);
            var entidade = new Entity(esquema);
            entidade.Set(CampoDoJson, JsonSerializer.Serialize(dados));
            elementoDeDados.SetEntity(entidade);

            transacao.Commit();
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
            construtor.SetDocumentation("JFS Forge: estado da janela do Armador de Paredes (JSON).");
            construtor.AddSimpleField(CampoDoJson, typeof(string));
            return construtor.Finish();
        }
    }
}
