using Autodesk.Revit.DB;
using JFSForge.Core.PrimeiraFiada.Existentes;
using JFSForge.Core.PrimeiraFiada.Geometria;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>
    /// Lê os blocos já lançados numa fiada em volta das paredes processadas (D5): Modelo genérico com Comentário de tipo
    /// "Bloco", origem na cota da fiada (base da parede + altura da fiada × (número − 1)); blocos de outras fiadas ficam de fora.
    /// </summary>
    internal static class LeitorDeBlocosExistentes
    {
        /// <summary>Diferença de cota aceita entre a origem do bloco e a cota da fiada.</summary>
        private const double ToleranciaDeCotaCm = 3;

        private const string ComentarioDeTipoDoBloco = "Bloco";

        /// <param name="alturaAcimaDaBaseCm">0 para a 1ª fiada; 20 para a 2ª (altura da fiada).</param>
        public static List<BlocoExistente> Ler(Document documento, IReadOnlyList<ParedeLida> processadas, double margemCm, double alturaAcimaDaBaseCm = 0)
        {
            var tolerancia = LeitorDeParedes.EmUnidadesInternas(ToleranciaDeCotaCm);
            var faixasDeCota = processadas
                .Select(parede => LeitorDeParedes.EmUnidadesInternas(parede.CotaDaBaseCm + alturaAcimaDaBaseCm))
                .Select(cota => (minima: cota - tolerancia, maxima: cota + tolerancia))
                .ToList();

            return LerNasFaixas(documento, processadas, margemCm, faixasDeCota);
        }

        /// <summary>Blocos de todas as fiadas na altura das paredes (da base ao topo de cada uma) — usado pelo Limpar parede.</summary>
        public static List<BlocoExistente> LerTodasAsFiadas(Document documento, IReadOnlyList<ParedeLida> paredes, double margemCm)
        {
            var tolerancia = LeitorDeParedes.EmUnidadesInternas(ToleranciaDeCotaCm);
            var faixasDeCota = paredes
                .Select(parede => parede.Parede.get_BoundingBox(null))
                .Where(caixa => caixa != null)
                .Select(caixa => (minima: caixa.Min.Z - tolerancia, maxima: caixa.Max.Z + tolerancia))
                .ToList();

            return LerNasFaixas(documento, paredes, margemCm, faixasDeCota);
        }

        /// <summary>Blocos em volta das paredes (caixa em planta + margem) com a origem dentro de alguma faixa de cota.</summary>
        private static List<BlocoExistente> LerNasFaixas(Document documento, IReadOnlyList<ParedeLida> paredes, double margemCm,
                                                         List<(double minima, double maxima)> faixasDeCota)
        {
            if (paredes.Count == 0 || faixasDeCota.Count == 0)
                return new List<BlocoExistente>();

            var margem = LeitorDeParedes.EmUnidadesInternas(margemCm);
            var caixas = paredes.Select(parede => parede.Parede.get_BoundingBox(null)).Where(caixa => caixa != null).ToList();

            var minimo = new XYZ(caixas.Min(caixa => caixa.Min.X) - margem, caixas.Min(caixa => caixa.Min.Y) - margem, faixasDeCota.Min(faixa => faixa.minima));
            var maximo = new XYZ(caixas.Max(caixa => caixa.Max.X) + margem, caixas.Max(caixa => caixa.Max.Y) + margem, faixasDeCota.Max(faixa => faixa.maxima));

            var blocos = new List<BlocoExistente>();

            var instancias = new FilteredElementCollector(documento)
                .OfCategory(BuiltInCategory.OST_GenericModel)
                .WhereElementIsNotElementType()
                .WherePasses(new BoundingBoxIntersectsFilter(new Outline(minimo, maximo)))
                .OfType<FamilyInstance>();

            foreach (var instancia in instancias)
            {
                if (instancia.Symbol.get_Parameter(BuiltInParameter.ALL_MODEL_TYPE_COMMENTS)?.AsString() != ComentarioDeTipoDoBloco)
                    continue;

                var transformacao = instancia.GetTransform();
                var origem = transformacao.Origin;
                if (!faixasDeCota.Any(faixa => origem.Z >= faixa.minima && origem.Z <= faixa.maxima))
                    continue;

                var comprimento = instancia.Symbol.LookupParameter("Comprimento")?.AsDouble();
                var largura = instancia.Symbol.LookupParameter("Largura")?.AsDouble();
                if (comprimento == null || largura == null)
                    continue;

                blocos.Add(new BlocoExistente(
                    new Vetor2(LeitorDeParedes.EmCentimetros(origem.X), LeitorDeParedes.EmCentimetros(origem.Y)),
                    new Vetor2(transformacao.BasisX.X, transformacao.BasisX.Y),
                    LeitorDeParedes.EmCentimetros(comprimento.Value),
                    LeitorDeParedes.EmCentimetros(largura.Value),
                    instancia.Id.Value.ToString()));
            }

            return blocos;
        }
    }
}
