using System.Text.Json;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;
using JFSForge.Core.Agrupador;

namespace JFSForge.Revit.Services.Agrupador
{
    /// <summary>
    /// Guarda no projeto (Extensible Storage, num DataStorage) os dados do agrupador avançado (docs/agrupador.md):
    /// interruptor, mestra de cada família, vínculos replicados e edição em andamento. Viaja com o .rvt.
    /// </summary>
    internal static class RepositorioDoAgrupador
    {
        /// <summary>GUID fixo do esquema. NUNCA mudar: é como o Revit acha os dados gravados nos projetos.</summary>
        private static readonly Guid GuidDoEsquema = new("A3D7C1E9-5B42-4F6A-9C08-2E71B4D95A63");

        private const string NomeDoEsquema = "JFSForgeAgrupador";
        private const string CampoDoJson = "Json";

        public static DadosDoAgrupador Carregar(Document documento)
        {
            var esquema = Schema.Lookup(GuidDoEsquema);
            if (esquema == null)
                return new DadosDoAgrupador();

            var entidade = ElementoDeDados(documento, esquema)?.GetEntity(esquema);
            if (entidade == null || !entidade.IsValid())
                return new DadosDoAgrupador();

            try
            {
                return JsonSerializer.Deserialize<DadosDoAgrupador>(entidade.Get<string>(CampoDoJson)) ?? new DadosDoAgrupador();
            }
            catch (JsonException)
            {
                return new DadosDoAgrupador();
            }
        }

        /// <summary>G1: o agrupador avançado está ligado neste projeto? (desligado por padrão)</summary>
        public static bool EstaLigado(Document documento) => Carregar(documento).Ligado;

        /// <summary>Grava no projeto. Precisa de uma transação aberta (entra no mesmo desfazer da operação).</summary>
        public static void Gravar(Document documento, DadosDoAgrupador dados)
        {
            var esquema = Esquema();
            var elementoDeDados = ElementoDeDados(documento, esquema) ?? DataStorage.Create(documento);
            var entidade = new Entity(esquema);
            entidade.Set(CampoDoJson, JsonSerializer.Serialize(dados));
            elementoDeDados.SetEntity(entidade);
        }

        /// <summary>Carrega, altera e grava numa transação própria.</summary>
        public static void Alterar(Document documento, string nomeDaTransacao, Action<DadosDoAgrupador> alteracao)
        {
            using var transacao = new Transaction(documento, nomeDaTransacao);
            transacao.Start();
            var dados = Carregar(documento);
            alteracao(dados);
            Gravar(documento, dados);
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
            construtor.SetDocumentation("JFS Forge: agrupador avançado de paredes iguais (JSON).");
            construtor.AddSimpleField(CampoDoJson, typeof(string));
            return construtor.Finish();
        }
    }
}
