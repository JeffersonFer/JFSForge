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
        /// <param name="copias">Paredes de grupo fora do cálculo cujo representante está nele: os nós delas seguem o representante.</param>
        public static PlanoDaPrimeiraFiada PlanejarPrimeira(ParedesDoComando paredes, BlocosLidos primeiraFiada, ISet<int>? encontrosDecididosPorBlocos = null,
                                                            IReadOnlyList<CopiaDeGrupo>? copias = null)
        {
            var idsProcessados = paredes.IdsProcessados;
            // Os blocos antigos das cópias de grupo não contam: o OK vai trocá-los pelos do representante.
            var idsQueVaoMudar = copias is { Count: > 0 } ? idsProcessados.Concat(copias.Select(copia => copia.CopiaId)).ToHashSet() : idsProcessados;

            IReadOnlySet<string>? DecisaoPelosBlocos(No no)
            {
                var quemPassa = DecisaoPorBlocosExistentes.QuemPassa(no, paredes.EixosPorId, primeiraFiada.Todos, idsQueVaoMudar, paredes.Configuracao.Tolerancias);
                if (quemPassa != null)
                    encontrosDecididosPorBlocos?.Add(no.Id);
                return quemPassa;
            }

            // Caso especial (11/12): parede com aberturas e nó apertado na ponta é modulada sem portas e janelas.
            var eixos = Eixos(paredes);

            if (copias is { Count: > 0 })
                return DecisoesDasCopias.Planejar(eixos, paredes.Configuracao, idsProcessados, copias, DecisaoPelosBlocos);

            return PlanejadorComPrevisao.Planejar(eixos, paredes.Configuracao,
                paredesProcessadas: idsProcessados, decisoesFixas: DecisaoPelosBlocos);
        }

        /// <summary>2ª fiada sobre a 1ª existente (D13/D18). As paredes processadas precisam ter 1ª fiada.</summary>
        public static PlanoDaSegundaFiada PlanejarSegunda(ParedesDoComando paredes, BlocosLidos primeiraFiada)
            => PlanejadorDaSegundaFiada.Planejar(Eixos(paredes), paredes.Configuracao, paredes.IdsProcessados, primeiraFiada.Todos);

        /// <summary>
        /// Eixos para a modulação: as paredes com porta ou janela e um nó apertado numa ponta (o 54 não cabe; degrau na
        /// fachada, PAR5/PAR26) entram sem as aberturas, na 1ª e na 2ª (decisão do usuário, 11/12). As outras, como estão.
        /// </summary>
        internal static List<EixoDeParede> Eixos(ParedesDoComando paredes)
        {
            var eixos = paredes.EixosPorId.Values.ToList();
            if (!paredes.Configuracao.Aberturas.ConsiderarNaModulacao)
                return eixos;
            // A detecção enxerga também as paredes que tocam as vizinhas (o outro encontro do degrau); só as processadas mudam.
            var casoEspecial = NosApertados.ParedesSemAberturas(eixos.Concat(paredes.SegundaCamada()).ToList(), paredes.Configuracao)
                .Where(paredes.IdsProcessados.Contains).ToHashSet();
            return eixos.Select(eixo => casoEspecial.Contains(eixo.Id)
                ? eixo.ComAberturas(eixo.Aberturas.Where(abertura => abertura.Tipo != JFSForge.Core.PrimeiraFiada.Aberturas.TipoDeAbertura.Janela))
                : eixo).ToList();
        }

        /// <summary>Juntas variáveis só das paredes processadas (as vizinhas não recebem blocos nem são pintadas).</summary>
        public static IReadOnlyDictionary<string, List<TrechoComJuntaVariavel>> SoDasProcessadas(
            IReadOnlyDictionary<string, List<TrechoComJuntaVariavel>> porParede, IReadOnlySet<string> idsProcessados)
            => porParede.Where(item => idsProcessados.Contains(item.Key)).ToDictionary(item => item.Key, item => item.Value);
    }
}
