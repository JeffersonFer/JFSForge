using Autodesk.Revit.DB;
using JFSForge.Core.Elevacoes;

namespace JFSForge.Revit.Services.Elevacoes
{
    /// <summary>
    /// Filtro de vista que pinta de vermelho, nas plantas, os marcadores das elevações de detalhe: regra "Nome da vista
    /// contém" com cada texto das regras de detalhe (qualquer um). Existe só enquanto há elevação de detalhe pelo nome;
    /// sem nenhuma (apagadas ou renomeadas), o filtro é apagado. Em planta com modelo de vista que controla os filtros,
    /// vai no modelo.
    /// </summary>
    internal static class FiltroDeDetalhes
    {
        public const string Nome = "JFS - Elevações de detalhe";
        private static readonly ElementId NomeDaVista = new(BuiltInParameter.VIEW_NAME);
        private const string SemCategorias = "O Revit não deixa filtrar os marcadores de elevação pelo nome da vista: sem filtro vermelho.";

        /// <summary>O filtro precisa ser criado, aplicado em alguma planta ou apagado.</summary>
        public static bool PrecisaSincronizar(Document doc, DadosDasElevacoes dados, bool haDetalhesPeloNome)
        {
            var filtro = Existente(doc);
            if (!Deve(doc, dados, haDetalhesPeloNome))
                return filtro != null;
            return filtro == null || dados.FiltroDesatualizado() || Alvos(doc).Any(vista => !vista.IsFilterApplied(filtro.Id));
        }

        /// <summary>Como o filtro está agora, para a janela: existe, em quantas vistas/modelos, e por que não pode existir.</summary>
        public static (bool Ativo, int Vistas, string? Problema) Estado(Document doc)
        {
            if (Categorias(doc).Count == 0)
                return (false, 0, SemCategorias);
            var filtro = Existente(doc);
            return filtro == null ? (false, 0, null) : (true, Alvos(doc).Count(vista => vista.IsFilterApplied(filtro.Id)), null);
        }

        /// <summary>
        /// Cria, remonta (regras diferentes das do filtro) e aplica o filtro nas plantas, ou apaga se não há mais detalhe
        /// pelo nome (transação aberta; grava as regras com que montou). Devolve o que não deu para fazer, ou null.
        /// </summary>
        public static string? Sincronizar(Document doc, DadosDasElevacoes dados, bool haDetalhesPeloNome)
        {
            var filtro = Existente(doc);
            if (!Deve(doc, dados, haDetalhesPeloNome))
            {
                if (filtro != null)
                    doc.Delete(filtro.Id);
                dados.RegrasNoFiltro = new List<string>();
                RepositorioDeElevacoes.Gravar(doc, dados);
                return Categorias(doc).Count == 0 && haDetalhesPeloNome
                    ? SemCategorias
                    : null;
            }

            if (filtro == null)
                filtro = ParameterFilterElement.Create(doc, Nome, Categorias(doc), Regra(dados.RegrasDeDetalhe));
            else if (dados.FiltroDesatualizado())
                filtro.SetElementFilter(Regra(dados.RegrasDeDetalhe));
            dados.RegrasNoFiltro = RegrasDeDetalhePeloNome.Limpas(dados.RegrasDeDetalhe);
            RepositorioDeElevacoes.Gravar(doc, dados);

            var vermelho = new OverrideGraphicSettings()
                .SetProjectionLineColor(new Color(255, 0, 0))
                .SetCutLineColor(new Color(255, 0, 0));
            var falharam = new List<string>();
            foreach (var vista in Alvos(doc).Where(vista => !vista.IsFilterApplied(filtro.Id)))
            {
                try
                {
                    vista.AddFilter(filtro.Id);
                    vista.SetFilterOverrides(filtro.Id, vermelho);
                    vista.SetFilterVisibility(filtro.Id, true);
                }
                catch (Autodesk.Revit.Exceptions.ApplicationException)
                {
                    falharam.Add(vista.Name);
                }
            }
            return falharam.Count == 0 ? null : $"Filtro de detalhes não aplicado em: {string.Join(", ", falharam.Take(8))}.";
        }

        private static bool Deve(Document doc, DadosDasElevacoes dados, bool haDetalhesPeloNome) =>
            haDetalhesPeloNome && RegrasDeDetalhePeloNome.Limpas(dados.RegrasDeDetalhe).Count > 0 && Categorias(doc).Count > 0;

        private static ParameterFilterElement? Existente(Document doc) =>
            new FilteredElementCollector(doc)
                .OfClass(typeof(ParameterFilterElement))
                .Cast<ParameterFilterElement>()
                .FirstOrDefault(filtro => filtro.Name == Nome);

        /// <summary>As categorias dos marcadores de elevação que o Revit deixa filtrar pelo nome da vista.</summary>
        private static List<ElementId> Categorias(Document doc)
        {
            var filtraveis = ParameterFilterUtilities.GetAllFilterableCategories();
            return new[] { BuiltInCategory.OST_Elev, BuiltInCategory.OST_Viewers }
                .Select(categoria => new ElementId(categoria))
                .Where(filtraveis.Contains)
                .Where(categoria => ParameterFilterUtilities.GetFilterableParametersInCommon(doc, new List<ElementId> { categoria }).Contains(NomeDaVista))
                .ToList();
        }

        /// <summary>Nome da vista contém algum texto das regras (o "contém" do Revit não diferencia maiúsculas).</summary>
        private static ElementFilter Regra(IEnumerable<string> regras)
        {
            var filtros = RegrasDeDetalhePeloNome.Limpas(regras)
                .Select(regra => (ElementFilter)new ElementParameterFilter(ParameterFilterRuleFactory.CreateContainsRule(NomeDaVista, regra)))
                .ToList();
            return filtros.Count == 1 ? filtros[0] : new LogicalOrFilter(filtros);
        }

        /// <summary>
        /// Onde o filtro vai: cada planta; se o modelo de vista dela controla os filtros, o modelo (vale para todas as
        /// plantas dele).
        /// </summary>
        private static List<View> Alvos(Document doc)
        {
            var filtrosDoModelo = new ElementId(BuiltInParameter.VIS_GRAPHICS_FILTERS);
            var alvos = new Dictionary<ElementId, View>();
            foreach (var planta in new FilteredElementCollector(doc).OfClass(typeof(ViewPlan)).Cast<ViewPlan>().Where(planta => !planta.IsTemplate))
            {
                View alvo = planta.ViewTemplateId != ElementId.InvalidElementId
                    && doc.GetElement(planta.ViewTemplateId) is View modelo
                    && !modelo.GetNonControlledTemplateParameterIds().Contains(filtrosDoModelo)
                        ? modelo
                        : planta;
                if (alvo.AreGraphicsOverridesAllowed())
                    alvos[alvo.Id] = alvo;
            }
            return alvos.Values.ToList();
        }
    }
}
