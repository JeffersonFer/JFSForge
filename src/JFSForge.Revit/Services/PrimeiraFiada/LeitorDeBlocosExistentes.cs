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
            if (processadas.Count == 0)
                return new List<BlocoExistente>();

            var margem = LeitorDeParedes.EmUnidadesInternas(margemCm);
            var tolerancia = LeitorDeParedes.EmUnidadesInternas(ToleranciaDeCotaCm);
            var caixas = processadas.Select(parede => parede.Parede.get_BoundingBox(null)).Where(caixa => caixa != null).ToList();
            var cotasDasBases = processadas.Select(parede => LeitorDeParedes.EmUnidadesInternas(parede.CotaDaBaseCm + alturaAcimaDaBaseCm)).ToList();

            var minimo = new XYZ(caixas.Min(caixa => caixa.Min.X) - margem, caixas.Min(caixa => caixa.Min.Y) - margem, cotasDasBases.Min() - tolerancia);
            var maximo = new XYZ(caixas.Max(caixa => caixa.Max.X) + margem, caixas.Max(caixa => caixa.Max.Y) + margem, cotasDasBases.Max() + tolerancia);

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
                if (!cotasDasBases.Any(cota => Math.Abs(origem.Z - cota) <= tolerancia))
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
