using JFSForge.Core.PrimeiraFiada.Existentes;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using JFSForge.Core.PrimeiraFiada.Nos;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>
    /// Cálculo da 1ª e da 2ª fiada sobre as paredes lidas do modelo, sem diálogos: o mesmo para os botões 1ª Fiada, 2ª Fiada
    /// e Edição (D20). Os blocos existentes em volta são restrição (D5).
    /// </summary>
    internal static class PlanejamentoDasFiadas
    {
        /// <summary>
        /// 1ª fiada: encontros com blocos existentes seguem esses blocos (D5); os demais seguem as regras e a otimização.
        /// </summary>
        /// <param name="encontrosDecididosPorBlocos">Recebe os Ids dos nós decididos pelos blocos (para o relatório); opcional.</param>
        public static PlanoDaPrimeiraFiada PlanejarPrimeira(ParedesDoComando paredes, BlocosLidos primeiraFiada, ISet<int>? encontrosDecididosPorBlocos = null)
        {
            var idsProcessados = paredes.IdsProcessados;

            IReadOnlySet<string>? DecisaoPelosBlocos(No no)
            {
                var quemPassa = DecisaoPorBlocosExistentes.QuemPassa(no, paredes.EixosPorId, primeiraFiada.Todos, idsProcessados, paredes.Configuracao.Tolerancias);
                if (quemPassa != null)
                    encontrosDecididosPorBlocos?.Add(no.Id);
                return quemPassa;
            }

            return PlanejadorComPrevisao.Planejar(paredes.EixosPorId.Values, paredes.Configuracao,
                paredesProcessadas: idsProcessados, decisoesFixas: DecisaoPelosBlocos);
        }

        /// <summary>2ª fiada sobre a 1ª existente (D13/D18). As paredes processadas precisam ter 1ª fiada.</summary>
        public static PlanoDaSegundaFiada PlanejarSegunda(ParedesDoComando paredes, BlocosLidos primeiraFiada)
            => PlanejadorDaSegundaFiada.Planejar(paredes.EixosPorId.Values, paredes.Configuracao, paredes.IdsProcessados, primeiraFiada.Todos);

        /// <summary>Juntas variáveis só das paredes processadas (as vizinhas não recebem blocos nem são pintadas).</summary>
        public static IReadOnlyDictionary<string, List<TrechoComJuntaVariavel>> SoDasProcessadas(
            IReadOnlyDictionary<string, List<TrechoComJuntaVariavel>> porParede, IReadOnlySet<string> idsProcessados)
            => porParede.Where(item => idsProcessados.Contains(item.Key)).ToDictionary(item => item.Key, item => item.Value);
    }
}
