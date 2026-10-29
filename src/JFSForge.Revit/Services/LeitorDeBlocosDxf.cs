using Autodesk.Revit.DB;

namespace JFSForge.Revit.Services
{
    /// <summary>
    /// Uma instância de bloco encontrada dentro de um DXF ou DWG importado.
    /// </summary>
    public class BlocoDxf
    {
        /// <summary>Nome do bloco já sem o prefixo do arquivo (ex.: P3515G1).</summary>
        public string Nome { get; set; } = string.Empty;

        /// <summary>Nome como vem da API (ex.: TIPO 8-17 A.DXF.P3515G1).</summary>
        public string NomeCompleto { get; set; } = string.Empty;

        public string NomeDoImport { get; set; } = string.Empty;
        public ElementId ImportId { get; set; } = ElementId.InvalidElementId;
        public ElementId SymbolId { get; set; } = ElementId.InvalidElementId;
        public XYZ Posicao { get; set; } = XYZ.Zero;

        /// <summary>Rotação no plano XY, em graus, a partir do eixo X do bloco.</summary>
        public double RotacaoGraus { get; set; }

        /// <summary>Eixo X do bloco já no sistema do projeto. Útil quando o ângulo não basta.</summary>
        public XYZ EixoX { get; set; } = XYZ.BasisX;

        /// <summary>Profundidade do aninhamento: 1 é bloco direto no DXF, 2 é bloco dentro de bloco.</summary>
        public int Nivel { get; set; }
    }

    public class ResumoDeBlocosDxf
    {
        public int Imports { get; set; }
        public List<BlocoDxf> Blocos { get; } = new List<BlocoDxf>();
        public List<string> Falhas { get; } = new List<string>();

        public IEnumerable<IGrouping<string, BlocoDxf>> PorNome()
            => Blocos.GroupBy(b => b.Nome).OrderByDescending(g => g.Count());

        public string ParaTexto(int exemplosPorNome = 2, int maximoDeNomes = 25)
        {
            var texto =
                $"Imports lidos: {Imports}\n" +
                $"Instâncias de bloco: {Blocos.Count}\n" +
                $"Nomes distintos: {Blocos.Select(b => b.Nome).Distinct().Count()}\n";

            foreach (var grupo in PorNome().Take(maximoDeNomes))
            {
                texto += $"\n{grupo.Key} ({grupo.Count()}x)";

                foreach (var bloco in grupo.Take(exemplosPorNome))
                {
                    var x = UnitUtils.ConvertFromInternalUnits(bloco.Posicao.X, UnitTypeId.Centimeters);
                    var y = UnitUtils.ConvertFromInternalUnits(bloco.Posicao.Y, UnitTypeId.Centimeters);

                    texto += $"\n   ({x:F1}, {y:F1}) cm, {bloco.RotacaoGraus:F1}°, nível {bloco.Nivel}";
                }
            }

            if (Falhas.Count > 0)
                texto += "\n\nFalhas:\n" + string.Join("\n", Falhas.Take(10));

            return texto;
        }
    }

    public static class LeitorDeBlocosDxf
    {
        private const int NivelMaximo = 3;

        /// <summary>
        /// Lê as instâncias de bloco de um CAD importado, com nome, posição e rotação
        /// já no sistema de coordenadas do projeto. Não altera nada no modelo.
        /// </summary>
        public static ResumoDeBlocosDxf Executar(Document doc, ImportInstance import)
            => Executar(doc, new List<ImportInstance> { import });

        /// <summary>
        /// Mesma leitura, para todos os CAD importados (não vinculados) do documento.
        /// </summary>
        public static ResumoDeBlocosDxf Executar(Document doc)
        {
            var imports = new FilteredElementCollector(doc)
                .OfClass(typeof(ImportInstance))
                .Cast<ImportInstance>()
                .Where(i => !i.IsLinked)
                .ToList();

            return Executar(doc, imports);
        }

        private static ResumoDeBlocosDxf Executar(Document doc, List<ImportInstance> imports)
        {
            var resumo = new ResumoDeBlocosDxf { Imports = imports.Count };

            var opcoes = new Options
            {
                ComputeReferences = false,
                DetailLevel = ViewDetailLevel.Fine,
                IncludeNonVisibleObjects = true
            };

            foreach (var import in imports)
            {
                try
                {
                    var geometria = import.get_Geometry(opcoes);

                    if (geometria == null)
                    {
                        resumo.Falhas.Add($"Import {import.Id}: sem geometria");
                        continue;
                    }

                    var nomeDoImport = import.Category?.Name ?? import.Name;

                    foreach (var objeto in geometria)
                    {
                        if (objeto is not GeometryInstance raiz)
                            continue;

                        // O nível 1 é o próprio CAD. Os blocos estão dentro dele,
                        // e vêm por GetSymbolGeometry (GetInstanceGeometry devolve
                        // a geometria achatada, sem as instâncias).
                        foreach (var interno in raiz.GetSymbolGeometry())
                            Percorrer(interno, import.Id, nomeDoImport, raiz.Transform, 1, resumo);
                    }
                }
                catch (Exception ex)
                {
                    resumo.Falhas.Add($"Import {import.Id}: {ex.Message}");
                }
            }

            return resumo;
        }

        private static void Percorrer(
            GeometryObject objeto,
            ElementId importId,
            string nomeDoImport,
            Transform acumulada,
            int nivel,
            ResumoDeBlocosDxf resumo)
        {
            if (nivel > NivelMaximo)
                return;

            if (objeto is not GeometryInstance instancia)
                return;

            // Transform do bloco combinado com o do CAD e o dos blocos que o contêm.
            var transform = acumulada.Multiply(instancia.Transform);
            var nomeCompleto = ObterNome(instancia);

            resumo.Blocos.Add(new BlocoDxf
            {
                Nome = SomenteNomeDoBloco(nomeCompleto, nomeDoImport),
                NomeCompleto = nomeCompleto,
                NomeDoImport = nomeDoImport,
                ImportId = importId,
                SymbolId = instancia.GetSymbolGeometryId().SymbolId,
                Posicao = transform.Origin,
                EixoX = transform.BasisX,
                RotacaoGraus = ObterRotacaoGraus(transform.BasisX),
                Nivel = nivel
            });

            foreach (var interno in instancia.GetSymbolGeometry())
                Percorrer(interno, importId, nomeDoImport, transform, nivel + 1, resumo);
        }

        private static string ObterNome(GeometryInstance instancia)
        {
            // GeometryInstance.Symbol foi removido a partir do Revit 2024.
            // A substituição oficial passa pelo SymbolGeometryId.
            var simbolo = instancia.GetDocument()?.GetElement(instancia.GetSymbolGeometryId().SymbolId);
            var nome = simbolo?.Name;

            return string.IsNullOrWhiteSpace(nome) ? "(sem nome)" : nome;
        }

        /// <summary>
        /// O nome vem como "ARQUIVO.DXF.NOMEDOBLOCO". Tira o prefixo do arquivo.
        /// </summary>
        private static string SomenteNomeDoBloco(string nomeCompleto, string nomeDoImport)
        {
            var prefixo = nomeDoImport + ".";

            if (nomeCompleto.StartsWith(prefixo, StringComparison.OrdinalIgnoreCase))
                return nomeCompleto.Substring(prefixo.Length);

            var ponto = nomeCompleto.LastIndexOf('.');

            return ponto >= 0 && ponto < nomeCompleto.Length - 1
                ? nomeCompleto.Substring(ponto + 1)
                : nomeCompleto;
        }

        private static double ObterRotacaoGraus(XYZ eixoX)
        {
            var angulo = Math.Atan2(eixoX.Y, eixoX.X) * 180.0 / Math.PI;

            return angulo < 0 ? angulo + 360.0 : angulo;
        }
    }
}