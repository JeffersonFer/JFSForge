using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;

namespace JFSForge.Revit.Services.ArmadorDeParedes
{
    /// <summary>
    /// Marca de dono do aço horizontal (docs/aco-no-agrupador.md): cada barra guarda o UniqueId da parede dona. A barra
    /// que atravessa um nó fica com a parede onde nasceu. Sem marca (projeto antigo, barra desenhada à mão), o dono é a
    /// parede que contém a barra (<see cref="LimpadorDeParedes.AcosDaParede"/>), e quem grava a marca é o Armador (ao
    /// armar de novo) ou o editor de grupos (no OK).
    /// </summary>
    internal static class DonoDoAco
    {
        private static readonly Guid GuidDoEsquema = new("B7E4C1A2-6D39-4F85-9A1C-3E52D8F7B406");
        private const string NomeDoEsquema = "JFSForgeDonoDoAco";
        private const string CampoDaParede = "ParedeUniqueId";

        /// <summary>Grava a parede dona nas barras. Precisa de transação.</summary>
        public static void Marcar(IEnumerable<Element> acos, Wall parede)
        {
            var esquema = Esquema();
            var campo = esquema.GetField(CampoDaParede);
            foreach (var aco in acos)
            {
                if (!aco.IsValidObject || Dono(aco) == parede.UniqueId)
                    continue;
                var entidade = new Entity(esquema);
                entidade.Set(campo, parede.UniqueId);
                aco.SetEntity(entidade);
            }
        }

        /// <summary>UniqueId da parede dona; null se a barra não tem marca.</summary>
        public static string? Dono(Element aco)
        {
            var esquema = Schema.Lookup(GuidDoEsquema);
            if (esquema == null)
                return null;
            var entidade = aco.GetEntity(esquema);
            if (!entidade.IsValid())
                return null;
            var valor = entidade.Get<string>(esquema.GetField(CampoDaParede));
            return string.IsNullOrEmpty(valor) ? null : valor;
        }

        /// <summary>Todas as barras marcadas do projeto, pelo UniqueId da parede dona (uma leitura só).</summary>
        public static Dictionary<string, List<FamilyInstance>> PorDono(Document documento)
        {
            var resultado = new Dictionary<string, List<FamilyInstance>>();
            if (Schema.Lookup(GuidDoEsquema) is not { } esquema)
                return resultado;
            foreach (var aco in new FilteredElementCollector(documento)
                         .OfCategory(BuiltInCategory.OST_StructuralFraming)
                         .WhereElementIsNotElementType()
                         .WherePasses(new ExtensibleStorageFilter(esquema.GUID))
                         .OfType<FamilyInstance>())
            {
                if (Dono(aco) is not { } dono)
                    continue;
                if (!resultado.TryGetValue(dono, out var lista))
                    resultado[dono] = lista = new List<FamilyInstance>();
                lista.Add(aco);
            }
            return resultado;
        }

        private static Schema Esquema()
        {
            var existente = Schema.Lookup(GuidDoEsquema);
            if (existente != null)
                return existente;

            var construtor = new SchemaBuilder(GuidDoEsquema);
            construtor.SetSchemaName(NomeDoEsquema);
            construtor.SetReadAccessLevel(AccessLevel.Public);
            construtor.SetWriteAccessLevel(AccessLevel.Public);
            construtor.SetDocumentation("JFS Forge: parede dona de cada barra de aço horizontal (agrupador).");
            construtor.AddSimpleField(CampoDaParede, typeof(string));
            return construtor.Finish();
        }
    }
}
