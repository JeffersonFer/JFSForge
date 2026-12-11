using Autodesk.Revit.DB;
using JFSForge.Core.PrimeiraFiada.Configuracao;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>Medidas que o Completar à mão e o autocompletar leem do mesmo jeito.</summary>
    internal static class MedidasDoCompletar
    {
        /// <summary>Altura da parede acima da base dela (cm); 0 se a parede não tem caixa.</summary>
        public static double AlturaDaParedeCm(ParedeLida parede)
        {
            var caixa = parede.Parede.get_BoundingBox(null);
            return caixa == null ? 0 : LeitorDeParedes.EmCentimetros(caixa.Max.Z) - parede.CotaDaBaseCm;
        }

        /// <summary>Junta da linha das paredes (a da primeira espessura configurada); 1 cm se nenhuma estiver.</summary>
        public static double JuntaCm(IEnumerable<ParedeLida> paredes, ConfiguracaoPrimeiraFiada configuracao) =>
            paredes.Select(parede => configuracao.LinhaPorEspessura(parede.Eixo.EspessuraCm)?.JuntaCm).FirstOrDefault(junta => junta != null) ?? 1;

        /// <summary>Ids dos blocos da parede numa fiada lida.</summary>
        public static List<ElementId> IdsDosBlocos(BlocosLidos blocos, string paredeId) =>
            blocos.PorParede.TryGetValue(paredeId, out var daParede)
                ? daParede.Select(bloco => new ElementId(long.Parse(bloco.Identificador))).ToList()
                : new List<ElementId>();
    }
}
