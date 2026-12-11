using System.IO;
using Autodesk.Revit.DB;
using JFSForge.Core.Niveis;

namespace JFSForge.Revit.Services.Niveis
{
    /// <summary>
    /// Parâmetro compartilhado "JFS_COTA_TOPO" (comprimento, instância) em pisos e vigas: a cota de topo arredondada,
    /// medida da referência escolhida. É nele que os filtros de nível comparam. Criado na primeira vez, por um arquivo
    /// de parâmetros temporário (o arquivo do usuário é restaurado em seguida).
    /// </summary>
    internal static class ParametroDeCotaDeTopo
    {
        public const string Nome = "JFS_COTA_TOPO";

        /// <summary>GUID fixo. NUNCA mudar: é como os filtros e os projetos acham o parâmetro.</summary>
        public static readonly Guid Guid = new("5E3B9A71-2C84-4D0F-B6E1-7A9C3D2F8B40");

        /// <summary>Garante o parâmetro ligado a pisos e vigas (transação aberta) e devolve o id dele.</summary>
        public static ElementId Garantir(Document doc)
        {
            var existente = SharedParameterElement.Lookup(doc, Guid);
            if (existente != null)
            {
                GarantirCategorias(doc, existente.GetDefinition());
                return existente.Id;
            }

            var app = doc.Application;
            var arquivoDoUsuario = app.SharedParametersFilename;
            var temporario = Path.Combine(Path.GetTempPath(), $"JFSForge_parametros_{System.Guid.NewGuid():N}.txt");
            File.WriteAllText(temporario, string.Empty);

            try
            {
                app.SharedParametersFilename = temporario;
                var arquivo = app.OpenSharedParameterFile();
                var grupo = arquivo.Groups.Create("JFS Forge");
                var definicao = grupo.Definitions.Create(new ExternalDefinitionCreationOptions(Nome, SpecTypeId.Length)
                {
                    GUID = Guid,
                    Description = "Cota de topo do piso/viga (JFS Forge · Níveis de pisos e vigas). Recalculada pela ferramenta.",
                    UserModifiable = false,
                });

                if (!doc.ParameterBindings.Insert(definicao, app.Create.NewInstanceBinding(Categorias(doc)), GroupTypeId.Data))
                    throw new InvalidOperationException($"Não foi possível criar o parâmetro {Nome} no projeto.");
            }
            finally
            {
                try { app.SharedParametersFilename = arquivoDoUsuario ?? string.Empty; } catch (Exception) { /* sem arquivo antes */ }
                try { File.Delete(temporario); } catch (IOException) { }
            }

            return SharedParameterElement.Lookup(doc, Guid)?.Id
                ?? throw new InvalidOperationException($"O parâmetro {Nome} não apareceu no projeto.");
        }

        /// <summary>Grava a cota de topo (arredondada) em cada piso/viga do nível (transação aberta). Devolve quantos falharam.</summary>
        public static int Gravar(Document doc, IEnumerable<NivelAgrupado> niveis)
        {
            var falhas = 0;
            foreach (var nivel in niveis)
            {
                var valor = Unidades.Mm(nivel.CotaMm);
                foreach (var topo in nivel.Elementos)
                {
                    var parametro = doc.GetElement(new ElementId(topo.Id))?.get_Parameter(Guid);
                    if (parametro == null || parametro.IsReadOnly || !parametro.Set(valor))
                        falhas++;
                }
            }
            return falhas;
        }

        private static CategorySet Categorias(Document doc)
        {
            var categorias = doc.Application.Create.NewCategorySet();
            categorias.Insert(Category.GetCategory(doc, BuiltInCategory.OST_Floors));
            categorias.Insert(Category.GetCategory(doc, BuiltInCategory.OST_StructuralFraming));
            return categorias;
        }

        /// <summary>Se alguém tirou uma das categorias do vínculo, devolve.</summary>
        private static void GarantirCategorias(Document doc, Definition definicao)
        {
            if (doc.ParameterBindings.get_Item(definicao) is not InstanceBinding vinculo)
                return;

            var faltando = Categorias(doc).Cast<Category>().Where(categoria => !vinculo.Categories.Contains(categoria)).ToList();
            if (faltando.Count == 0)
                return;

            foreach (var categoria in faltando)
                vinculo.Categories.Insert(categoria);
            doc.ParameterBindings.ReInsert(definicao, vinculo, GroupTypeId.Data);
        }
    }
}
