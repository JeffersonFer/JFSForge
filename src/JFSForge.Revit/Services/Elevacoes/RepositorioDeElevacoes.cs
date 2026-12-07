using System.Text.Json;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;
using JFSForge.Core.Elevacoes;

namespace JFSForge.Revit.Services.Elevacoes
{
    /// <summary>
    /// Guarda no projeto (Extensible Storage, num DataStorage) os conjuntos de elevação — que paredes cada elevação
    /// representa — e as margens do crop. Viaja com o .rvt e acompanha o desfazer do Revit.
    /// </summary>
    internal static class RepositorioDeElevacoes
    {
        /// <summary>GUID fixo do esquema. NUNCA mudar: é como o Revit acha os dados gravados nos projetos.</summary>
        private static readonly Guid GuidDoEsquema = new("6F0B9E52-3C1D-4A87-B2E4-9D5A7C1E8F30");

        private const string NomeDoEsquema = "JFSForgeElevacoes";
        private const string CampoDoJson = "Json";

        public static DadosDasElevacoes Carregar(Document documento)
        {
            var esquema = Schema.Lookup(GuidDoEsquema);
            if (esquema == null)
                return new DadosDasElevacoes();

            var entidade = ElementoDeDados(documento, esquema)?.GetEntity(esquema);
            if (entidade == null || !entidade.IsValid())
                return new DadosDasElevacoes();

            try
            {
                return JsonSerializer.Deserialize<DadosDasElevacoes>(entidade.Get<string>(CampoDoJson)) ?? new DadosDasElevacoes();
            }
            catch (JsonException)
            {
                return new DadosDasElevacoes();
            }
        }

        /// <summary>Grava no projeto. Precisa de uma transação aberta (entra no mesmo desfazer da operação).</summary>
        public static void Gravar(Document documento, DadosDasElevacoes dados)
        {
            var esquema = Esquema();
            var elementoDeDados = ElementoDeDados(documento, esquema) ?? DataStorage.Create(documento);
            var entidade = new Entity(esquema);
            entidade.Set(CampoDoJson, JsonSerializer.Serialize(dados));
            elementoDeDados.SetEntity(entidade);
        }

        /// <summary>Grava no projeto numa transação própria.</summary>
        public static void Salvar(Document documento, DadosDasElevacoes dados, string nomeDaTransacao = "Elevações · salvar vínculos")
        {
            using var transacao = new Transaction(documento, nomeDaTransacao);
            transacao.Start();
            Gravar(documento, dados);
            transacao.Commit();
        }

        /// <summary>Carrega os vínculos, faz o trabalho numa transação própria e grava (se pedido); devolve o resultado do trabalho.</summary>
        public static T NaTransacao<T>(Document documento, string nomeDaTransacao, Func<DadosDasElevacoes, T> trabalho, bool gravar = true)
        {
            using var transacao = new Transaction(documento, nomeDaTransacao);
            transacao.Start();
            var dados = Carregar(documento);
            var resultado = trabalho(dados);
            if (gravar)
                Gravar(documento, dados);
            transacao.Commit();
            return resultado;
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
            construtor.SetDocumentation("JFS Forge: conjuntos de paredes de cada elevação e margens do crop (JSON).");
            construtor.AddSimpleField(CampoDoJson, typeof(string));
            return construtor.Finish();
        }
    }
}
