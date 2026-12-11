using System.Text.Json;
using System.Text.Json.Serialization;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;

namespace JFSForge.Revit.Services.Niveis
{
    /// <summary>Guarda <see cref="DadosDeNiveis"/> no projeto (Extensible Storage, num DataStorage). Viaja com o .rvt.</summary>
    internal static class RepositorioDeNiveis
    {
        /// <summary>GUID fixo do esquema. NUNCA mudar: é como o Revit acha os dados gravados nos projetos.</summary>
        private static readonly Guid GuidDoEsquema = new("C4E8A2D1-7B36-4F59-A0E2-9D1B5C7F3A68");

        private const string NomeDoEsquema = "JFSForgeNiveisPisosVigas";
        private const string CampoDoJson = "Json";

        /// <summary>Mesmo formato das mensagens da janela: camelCase e enums como texto ("pontoBase").</summary>
        public static readonly JsonSerializerOptions Json = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        };

        /// <summary>Os dados gravados, com a configuração já normalizada; nada gravado (ou ilegível) = os padrões.</summary>
        public static DadosDeNiveis Carregar(Document doc)
        {
            var dados = Ler(doc) ?? new DadosDeNiveis();
            dados.Configuracao = (dados.Configuracao ?? new()).Normalizar();
            dados.CotasPorVista ??= new();
            dados.Legenda ??= new();
            dados.Legenda.Ids ??= new();
            return dados;
        }

        /// <summary>Grava (transação aberta).</summary>
        public static void Gravar(Document doc, DadosDeNiveis dados)
        {
            var esquema = Esquema();
            var elemento = ElementoDeDados(doc, esquema) ?? DataStorage.Create(doc);
            var entidade = new Entity(esquema);
            entidade.Set(CampoDoJson, JsonSerializer.Serialize(dados, Json));
            elemento.SetEntity(entidade);
        }

        private static DadosDeNiveis? Ler(Document doc)
        {
            var esquema = Schema.Lookup(GuidDoEsquema);
            var entidade = esquema == null ? null : ElementoDeDados(doc, esquema)?.GetEntity(esquema);
            if (entidade == null || !entidade.IsValid())
                return null;

            try
            {
                return JsonSerializer.Deserialize<DadosDeNiveis>(entidade.Get<string>(CampoDoJson), Json);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static DataStorage? ElementoDeDados(Document doc, Schema esquema) =>
            new FilteredElementCollector(doc)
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
            construtor.SetDocumentation("JFS Forge: configuração da ferramenta Níveis de pisos e vigas (JSON).");
            construtor.AddSimpleField(CampoDoJson, typeof(string));
            return construtor.Finish();
        }
    }
}
