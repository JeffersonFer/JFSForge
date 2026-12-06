using Autodesk.Revit.DB;
using JFSForge.Core.Domain;
using JFSForge.Revit.Domain.Deteccao;
using ParedeDoCore = JFSForge.Core.Domain.Entities.Parede;

namespace JFSForge.Revit.Services.ArmadorDeParedes
{
    /// <summary>Blocos de alvenaria que pertencem às paredes (usado na seleção das cintas e na limpeza).</summary>
    internal static class BlocosDaParede
    {
        /// <summary>
        /// Blocos das paredes, pela detecção do plugin (caixa → origem dentro do sólido da parede → orientação), a
        /// mesma do Agrupar Paredes: precisa e sem varrer o modelo inteiro.
        /// </summary>
        public static List<ElementId> Das(Document doc, IEnumerable<Wall> paredes)
        {
            var porCaixa = new DeteccaoBoundingBox(doc, TipoElementoAlvenaria.Bloco);
            var porSolido = new DeteccaoSolidOrigin(doc);
            var porOrientacao = new DeteccaoOrientacaoVetores(doc);

            return paredes
                .SelectMany(parede =>
                {
                    var elemento = new ParedeDoCore(parede.Id.Value.ToString());
                    var candidatos = porSolido.Refinar(elemento, porCaixa.Detectar(elemento));
                    return porOrientacao.Refinar(elemento, candidatos);
                })
                .Select(bloco => new ElementId(long.Parse(bloco.Identificador)))
                .Distinct()
                .ToList();
        }
    }
}
