using System.Text.Json;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;
using JFSForge.Core.Fluxo;

namespace JFSForge.Revit.Services.Fluxo
{
    /// <summary>
    /// Etapas feitas por parede (docs/agrupador.md, G16), num DataStorage próprio (Extensible Storage, JSON). Cada
    /// ferramenta registra dentro da própria transação, então o Ctrl+Z desfaz o registro junto com o trabalho.
    /// </summary>
    internal static class RepositorioDoFluxo
    {
        /// <summary>GUID fixo do esquema. NUNCA mudar: é como o Revit acha os dados gravados nos projetos.</summary>
        private static readonly Guid GuidDoEsquema = new("6C2F8E14-93B7-4D5A-A1E0-7B94D3C25F86");

        private const string NomeDoEsquema = "JFSForgeFluxoDaParede";
        private const string CampoDoJson = "Json";

        public static DadosDoFluxo Carregar(Document documento)
        {
            var esquema = Schema.Lookup(GuidDoEsquema);
            var entidade = esquema == null ? null : ElementoDeDados(documento, esquema)?.GetEntity(esquema);
            if (entidade == null || !entidade.IsValid())
                return new DadosDoFluxo();
            try
            {
                return JsonSerializer.Deserialize<DadosDoFluxo>(entidade.Get<string>(CampoDoJson)) ?? new DadosDoFluxo();
            }
            catch (JsonException)
            {
                return new DadosDoFluxo();
            }
        }

        /// <summary>A ferramenta da etapa rodou nestas paredes. Precisa de transação aberta.</summary>
        public static void Concluir(Document documento, IEnumerable<Wall> paredes, EtapaDaParede etapa) =>
            Alterar(documento, dados => dados.Concluir(Chaves(paredes), etapa));

        /// <summary>Limpar parede: zera o fluxo. Precisa de transação aberta.</summary>
        public static void Zerar(Document documento, IEnumerable<Wall> paredes) =>
            Alterar(documento, dados => dados.Zerar(Chaves(paredes)));

        /// <summary>Limpar aço: volta para a etapa armar. Precisa de transação aberta.</summary>
        public static void TirarAco(Document documento, IEnumerable<Wall> paredes) =>
            Alterar(documento, dados => dados.TirarAco(Chaves(paredes)));

        /// <summary>Replicação do agrupador: as paredes do grupo ficam com as etapas da parede de referência. Precisa de transação.</summary>
        public static void Copiar(Document documento, Wall origem, IEnumerable<Wall> destinos) =>
            Alterar(documento, dados =>
            {
                var etapas = dados.Etapas(origem.UniqueId).ToList();
                foreach (var chave in Chaves(destinos))
                    if (etapas.Count == 0) dados.Paredes.Remove(chave);
                    else dados.Paredes[chave] = etapas.ToList();
            });

        /// <summary>Volta o fluxo inteiro a um estado lido antes (Cancelar do editor). Precisa de transação.</summary>
        public static void Gravar(Document documento, DadosDoFluxo dados) =>
            Alterar(documento, atual => atual.Paredes = dados.Paredes.ToDictionary(p => p.Key, p => p.Value.ToList()));

        /// <summary>
        /// Registro feito pela ferramenta não pode derrubar a ferramenta: falha aqui só deixa o fluxo sem atualizar.
        /// </summary>
        private static void Alterar(Document documento, Action<DadosDoFluxo> alteracao)
        {
            try
            {
                var dados = Carregar(documento);
                alteracao(dados);
                var esquema = Esquema();
                var elementoDeDados = ElementoDeDados(documento, esquema) ?? DataStorage.Create(documento);
                var entidade = new Entity(esquema);
                entidade.Set(CampoDoJson, JsonSerializer.Serialize(dados));
                elementoDeDados.SetEntity(entidade);
            }
            catch (Exception)
            {
                // Sem registro desta vez; a etapa aparece como pendente até a ferramenta rodar de novo.
            }
        }

        private static IEnumerable<string> Chaves(IEnumerable<Wall> paredes) => paredes.Select(p => p.UniqueId).Distinct().ToList();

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
            construtor.SetDocumentation("JFS Forge: etapas feitas por parede (fiadas, completar, compatibilizar, armar).");
            construtor.AddSimpleField(CampoDoJson, typeof(string));
            return construtor.Finish();
        }
    }
}
