using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Nos;

namespace JFSForge.Core.PrimeiraFiada.Modulacao
{
    /// <summary>
    /// Caso especial do degrau na fachada (decisão do usuário, 11/12/2026; PAR5 e PAR26 do TIPO TORREC): uma parede com
    /// janela com as duas pontas em nós apertados — outro encontro mais perto que meia peça de T + meia espessura, ou
    /// seja, o 54 do T não cabe — é lançada <b>sem considerar as janelas</b> (1ª e 2ª; portas continuam), porque assim a defasagem
    /// fecha bem. É uma configuração rara, e a fiada pode ser editada à mão se precisar. O compatibilizador corta na
    /// abertura depois, como em qualquer parede lançada sem aberturas. Nenhuma outra parede muda.
    /// </summary>
    public static class NosApertados
    {
        /// <summary>Ids das paredes com janela e as duas pontas em nós apertados.</summary>
        public static IReadOnlySet<string> ParedesSemAberturas(IReadOnlyCollection<EixoDeParede> eixos, ConfiguracaoPrimeiraFiada configuracao)
        {
            var resultado = new HashSet<string>();
            if (!configuracao.Aberturas.ConsiderarNaModulacao || eixos.All(eixo => eixo.Aberturas.Count == 0))
                return resultado;

            var paredes = eixos.ToDictionary(eixo => eixo.Id);
            var grafo = MontadorDeGrafo.Montar(eixos, configuracao.Tolerancias);
            var encontros = grafo.Nos.Where(no => no.Paredes.Count() > 1).ToList();

            bool Apertado(No no)
            {
                var espessura = no.Paredes.Where(paredes.ContainsKey).Select(id => paredes[id].EspessuraCm).DefaultIfEmpty(14).Max();
                var pecaDeT = configuracao.LinhaPorEspessura(espessura)?.Principal(PapelPeca.T)?.ComprimentoCm ?? 54;
                var limite = pecaDeT / 2.0 + espessura / 2.0;
                return encontros.Any(outro => outro.Id != no.Id && (outro.Posicao - no.Posicao).Comprimento < limite);
            }

            foreach (var eixo in eixos.Where(eixo => eixo.Aberturas.Any(abertura => abertura.Tipo == Aberturas.TipoDeAbertura.Janela)))
            {
                var pontas = encontros.Where(no => no.Bracos.Any(braco => braco.ParedeId == eixo.Id && braco.ParedeTermina));
                // As duas pontas apertadas: a parede do meio do degrau (PAR5, PAR26). Com uma só (ex.: a PAR7, longa, com
                // portas), a modulação normal resolve.
                if (pontas.Count() == 2 && pontas.All(Apertado))
                    resultado.Add(eixo.Id);
            }
            return resultado;
        }

        /// <summary>Os eixos com as aberturas tiradas das paredes do caso especial (as outras ficam como estão).</summary>
        public static List<EixoDeParede> SemAberturasNasApertadas(IReadOnlyCollection<EixoDeParede> eixos, ConfiguracaoPrimeiraFiada configuracao,
                                                                 out IReadOnlySet<string> paredesSemAberturas)
        {
            var ids = ParedesSemAberturas(eixos, configuracao);
            paredesSemAberturas = ids;
            // Só as janelas saem; portas cortam a 1ª e continuam valendo.
            return eixos.Select(eixo => ids.Contains(eixo.Id)
                ? eixo.ComAberturas(eixo.Aberturas.Where(abertura => abertura.Tipo != Aberturas.TipoDeAbertura.Janela))
                : eixo).ToList();
        }
    }
}
