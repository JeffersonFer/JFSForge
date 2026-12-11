using Autodesk.Revit.DB;
using JFSForge.Core.Niveis;

namespace JFSForge.Revit.Services.Niveis
{
    /// <summary>
    /// Um filtro de vista por nível ("JFS Nível +3,000"): pisos e vigas cujo JFS_COTA_TOPO é igual à cota do nível,
    /// pintados com a cor do nível. Vai em todas as vistas dos tipos marcados (plantas, elevações, cortes, 3D) e fica no
    /// TOPO da lista de filtros de cada uma, acima dos que já estavam (no Revit o filtro de cima vence). Quando o modelo
    /// de vista controla os filtros, vai no modelo. Filtros de níveis que deixaram de existir são apagados.
    /// </summary>
    internal static class FiltrosDeNiveis
    {
        /// <summary>Tolerância da regra de igualdade: o parâmetro guarda a cota já arredondada.</summary>
        private const double ToleranciaMm = 0.5;

        private static readonly HashSet<ViewType> Plantas = new() { ViewType.FloorPlan, ViewType.CeilingPlan, ViewType.EngineeringPlan, ViewType.AreaPlan };

        /// <summary>Resultado: em quantas vistas e modelos de vista entrou, e onde falhou.</summary>
        public sealed record Resultado(int Vistas, int Modelos, List<string> Falhas);

        /// <summary>
        /// Cria/atualiza os filtros e aplica nas vistas (transação aberta). Nível sem cor em <paramref name="cores"/>
        /// ("não colorir"): o filtro entra, na mesma ordem, sem sobreposição (fica a aparência do modelo de vista).
        /// </summary>
        public static Resultado Aplicar(Document doc, IReadOnlyList<NivelAgrupado> niveis, IReadOnlyDictionary<int, string> cores,
            VistasDosFiltros tipos, ElementId parametro)
        {
            var filtros = CriarOuAtualizar(doc, niveis, parametro);
            var solido = GraficosDeNiveis.PreenchimentoSolido(doc);
            var pinturas = filtros.ToDictionary(
                par => par.Filtro,
                par => cores.TryGetValue(par.CotaMm, out var cor) ? GraficosDeNiveis.Pintura(GraficosDeNiveis.Cor(cor), solido) : new OverrideGraphicSettings());
            var deNivel = filtros.Select(par => par.Filtro).ToList();

            int vistas = 0, modelos = 0;
            var falhas = new List<string>();
            foreach (var alvo in Alvos(doc, tipos))
            {
                try
                {
                    PorNoTopo(alvo, deNivel, pinturas);
                    if (alvo.IsTemplate) modelos++; else vistas++;
                }
                catch (Autodesk.Revit.Exceptions.ApplicationException erro)
                {
                    falhas.Add($"{alvo.Name}: {erro.Message}");
                }
            }

            return new Resultado(vistas, modelos, falhas);
        }

        /// <summary>Quantas vistas de cada tipo o projeto tem (para a janela).</summary>
        public static (int Plantas, int Elevacoes, int Cortes, int Vistas3D) Contar(Document doc)
        {
            var vistas = VistasDoProjeto(doc).ToList();
            return (vistas.Count(v => Plantas.Contains(v.ViewType)), vistas.Count(v => v.ViewType == ViewType.Elevation),
                vistas.Count(v => v.ViewType == ViewType.Section), vistas.Count(v => v.ViewType == ViewType.ThreeD));
        }

        private static List<(int CotaMm, ElementId Filtro)> CriarOuAtualizar(Document doc, IReadOnlyList<NivelAgrupado> niveis, ElementId parametro)
        {
            var categorias = new List<ElementId> { new(BuiltInCategory.OST_Floors), new(BuiltInCategory.OST_StructuralFraming) };
            var existentes = new FilteredElementCollector(doc)
                .OfClass(typeof(ParameterFilterElement))
                .Cast<ParameterFilterElement>()
                .Where(filtro => filtro.Name.StartsWith(AgrupadorDeNiveis.PrefixoDosNomes, StringComparison.Ordinal))
                .ToDictionary(filtro => filtro.Name);

            var nomes = niveis.Select(nivel => nivel.Nome).ToHashSet();
            var obsoletos = existentes.Where(par => !nomes.Contains(par.Key)).Select(par => par.Value.Id).ToList();
            if (obsoletos.Count > 0)
            {
                doc.Delete(obsoletos);
                doc.Regenerate(); // as vistas deixam de listar os filtros apagados
            }

            var filtros = new List<(int, ElementId)>();
            foreach (var nivel in niveis)
            {
                var regra = new ElementParameterFilter(
                    ParameterFilterRuleFactory.CreateEqualsRule(parametro, Unidades.Mm(nivel.CotaMm), Unidades.Mm(ToleranciaMm)));

                if (existentes.TryGetValue(nivel.Nome, out var filtro))
                {
                    filtro.SetCategories(categorias);
                    filtro.SetElementFilter(regra);
                }
                else
                {
                    filtro = ParameterFilterElement.Create(doc, nivel.Nome, categorias, regra);
                }
                filtros.Add((nivel.CotaMm, filtro.Id));
            }
            return filtros;
        }

        /// <summary>
        /// Deixa os filtros de nível no topo da lista da vista, com a pintura de cada um. Se não estão lá, tira todos e
        /// põe de volta na ordem de <see cref="OrdemDosFiltros"/>, restaurando de cada filtro antigo a sobreposição, a
        /// visibilidade e o ligado/desligado.
        /// </summary>
        private static void PorNoTopo(View alvo, List<ElementId> deNivel, IReadOnlyDictionary<ElementId, OverrideGraphicSettings> pinturas)
        {
            // Só filtros que ainda existem: um id de filtro apagado na lista daria "objeto não é válido".
            var doc = alvo.Document;
            var atuais = alvo.GetOrderedFilters().Where(id => doc.GetElement(id) != null).ToList();
            if (!OrdemDosFiltros.JaEstaoNoTopo(atuais, deNivel))
            {
                var deNivelSet = deNivel.ToHashSet();
                var ajustesDosOutros = atuais.Where(id => !deNivelSet.Contains(id))
                    .ToDictionary(id => id, id => (Pintura: alvo.GetFilterOverrides(id), Visivel: alvo.GetFilterVisibility(id), Ligado: alvo.GetIsFilterEnabled(id)));

                foreach (var id in atuais)
                    alvo.RemoveFilter(id);

                foreach (var id in OrdemDosFiltros.ComOsDeNivelNoTopo(atuais, deNivel))
                {
                    alvo.AddFilter(id);
                    if (ajustesDosOutros.TryGetValue(id, out var ajuste))
                    {
                        alvo.SetFilterOverrides(id, ajuste.Pintura);
                        alvo.SetFilterVisibility(id, ajuste.Visivel);
                        alvo.SetIsFilterEnabled(id, ajuste.Ligado);
                    }
                }
            }

            foreach (var id in deNivel)
            {
                alvo.SetFilterOverrides(id, pinturas[id]);
                alvo.SetFilterVisibility(id, true);
                alvo.SetIsFilterEnabled(id, true);
            }
        }

        /// <summary>
        /// Vistas dos tipos marcados; quando o modelo de vista dela controla os filtros, o modelo (uma vez só, vale para
        /// todas as vistas dele).
        /// </summary>
        private static IEnumerable<View> Alvos(Document doc, VistasDosFiltros tipos)
        {
            var filtrosDoModelo = new ElementId(BuiltInParameter.VIS_GRAPHICS_FILTERS);
            var vistos = new HashSet<ElementId>();

            foreach (var vista in VistasDoProjeto(doc).Where(vista => Marcada(vista, tipos)))
            {
                View alvo = vista;
                if (vista.ViewTemplateId != ElementId.InvalidElementId && doc.GetElement(vista.ViewTemplateId) is View modelo
                    && !modelo.GetNonControlledTemplateParameterIds().Contains(filtrosDoModelo))
                    alvo = modelo;

                if (vistos.Add(alvo.Id))
                    yield return alvo;
            }
        }

        private static IEnumerable<View> VistasDoProjeto(Document doc) =>
            new FilteredElementCollector(doc).OfClass(typeof(View)).Cast<View>()
                .Where(vista => !vista.IsTemplate && vista.AreGraphicsOverridesAllowed());

        private static bool Marcada(View vista, VistasDosFiltros tipos) =>
            (tipos.Plantas && Plantas.Contains(vista.ViewType))
            || (tipos.Elevacoes && vista.ViewType == ViewType.Elevation)
            || (tipos.Cortes && vista.ViewType == ViewType.Section)
            || (tipos.Vistas3D && vista.ViewType == ViewType.ThreeD);
    }
}
