using Autodesk.Revit.DB;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Existentes;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using JFSForge.Core.PrimeiraFiada.Nos;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>O que aconteceu num nó da Edição de nós, para as cores e o resumo do fim.</summary>
    internal sealed class ResultadoDaEdicaoDoNo
    {
        public ResultadoDaEdicaoDoNo(NoAlvo no) => No = no;

        public NoAlvo No { get; }

        /// <summary>Paredes do nó que foram refeitas.</summary>
        public List<Wall> Paredes { get; } = new();

        /// <summary>Quem passava na 1ª fiada antes e depois (Ids das paredes).</summary>
        public IReadOnlySet<string> PassavaAntes { get; set; } = new HashSet<string>();

        public IReadOnlySet<string> PassaAgora { get; set; } = new HashSet<string>();

        public int BlocosNaPrimeira { get; set; }

        public int BlocosNaSegunda { get; set; }

        public bool SegundaRefeita { get; set; }

        /// <summary>Paredes do nó com juntas variáveis depois de refeitas (1ª ou 2ª).</summary>
        public HashSet<string> ParedesForaDoModulo { get; } = new();

        public List<string> Avisos { get; } = new();

        /// <summary>Motivo de o nó não ter sido invertido; null se deu certo.</summary>
        public string? Erro { get; set; }
    }

    /// <summary>
    /// Edição de nós (D23): refaz as paredes de UM nó com a amarração invertida, sem diálogos. A 1ª fiada é refeita com o
    /// nó invertido e os outros nós como estão no modelo; se as paredes tinham 2ª fiada, ela é refeita sobre a 1ª nova.
    /// Abre e confirma as próprias transações: chamar dentro de um TransactionGroup, fora de qualquer Transaction.
    /// </summary>
    internal static class EdicaoDeNo
    {
        public static ResultadoDaEdicaoDoNo Processar(Document documento, NoAlvo alvo, ConfiguracaoPrimeiraFiada configuracao)
        {
            var resultado = new ResultadoDaEdicaoDoNo(alvo);
            try
            {
                var paredesDoNo = ParedesDoModelo(documento, alvo.Paredes);
                if (paredesDoNo.Count != alvo.Paredes.Count)
                {
                    resultado.Erro = "uma das paredes do nó não foi encontrada no modelo.";
                    return resultado;
                }

                resultado.Paredes.AddRange(paredesDoNo);
                if (RefazerPrimeira(documento, paredesDoNo, alvo, configuracao, resultado))
                    RefazerSegunda(documento, paredesDoNo, configuracao, resultado);
            }
            catch (Exception erro)
            {
                resultado.Erro = $"erro inesperado: {erro.Message}";
            }

            return resultado;
        }

        public static List<Wall> ParedesDoModelo(Document documento, IEnumerable<string> paredesIds)
            => paredesIds
                .Select(id => long.TryParse(id, out var valor) ? documento.GetElement(new ElementId(valor)) as Wall : null)
                .OfType<Wall>()
                .ToList();

        /// <summary>Refaz a 1ª com o nó invertido. Devolve se a 2ª deve ser refeita (deu certo e as paredes tinham 2ª).</summary>
        private static bool RefazerPrimeira(Document documento, List<Wall> paredesDoNo, NoAlvo alvo, ConfiguracaoPrimeiraFiada configuracao,
                                            ResultadoDaEdicaoDoNo resultado)
        {
            var paredes = Ler(documento, paredesDoNo, configuracao, resultado);
            if (paredes == null)
                return false;

            var ids = paredes.IdsProcessados;
            if (ids.Count != alvo.Paredes.Count)
            {
                resultado.Erro = "nem todas as paredes do nó puderam ser lidas. " + string.Join(" ", paredes.Avisos);
                return false;
            }

            var primeiraFiada = paredes.BlocosDaFiada(1);
            var tinhaSegunda = paredes.BlocosDaFiada(2).DasParedes(ids).Any();

            var decisoes = DecisaoComNoInvertido.Criar(alvo, paredes.EixosPorId, primeiraFiada.Todos, configuracao);
            var plano = PlanejadorComPrevisao.Planejar(PlanejamentoDasFiadas.Eixos(paredes), configuracao, paredesProcessadas: ids, decisoesFixas: decisoes);

            var noNoPlano = plano.Grafo.Nos.FirstOrDefault(no => alvo.Corresponde(no, configuracao.Tolerancias));
            if (noNoPlano == null)
            {
                resultado.Erro = "o nó não foi reconhecido de novo ao ler as paredes dele.";
                return false;
            }

            resultado.PassavaAntes = DecisaoComNoInvertido.ComoEsta(noNoPlano, paredes.EixosPorId, primeiraFiada.Todos, configuracao.Tolerancias)
                                     ?? new HashSet<string>();
            resultado.PassaAgora = plano.QuemPassa.TryGetValue(noNoPlano.Id, out var passaAgora) ? passaAgora : new HashSet<string>();

            var relancada = RelancamentoDasFiadas.Primeira(documento, paredes, plano, primeiraFiada, "Edição de nós: 1ª fiada");
            Registrar(resultado, relancada, "1ª fiada");
            resultado.BlocosNaPrimeira = relancada.Lancamento.BlocosNaPrimeiraFiada;
            return tinhaSegunda;
        }

        private static void RefazerSegunda(Document documento, List<Wall> paredesDoNo, ConfiguracaoPrimeiraFiada configuracao, ResultadoDaEdicaoDoNo resultado)
        {
            // Lidas de novo: a 1ª acabou de ser refeita.
            var paredes = Ler(documento, paredesDoNo, configuracao, resultado);
            if (paredes == null)
                return;

            var relancada = RelancamentoDasFiadas.Segunda(documento, paredes, paredes.BlocosDaFiada(1), "Edição de nós: 2ª fiada");
            Registrar(resultado, relancada, "2ª fiada");
            resultado.SegundaRefeita = true;
            resultado.BlocosNaSegunda = relancada.Lancamento.BlocosNaSegundaFiada;
        }

        private static void Registrar(ResultadoDaEdicaoDoNo resultado, FiadaRelancada relancada, string fiada)
        {
            foreach (var (paredeId, trechos) in relancada.JuntasVariaveisPorParede)
                if (trechos.Count > 0)
                    resultado.ParedesForaDoModulo.Add(paredeId);
            if (relancada.LinhaIncompleta)
                resultado.Avisos.Add(RelancamentoDasFiadas.AvisoDeLinhaIncompleta(fiada));
            resultado.Avisos.AddRange(relancada.Lancamento.Avisos);
        }

        private static ParedesDoComando? Ler(Document documento, List<Wall> paredesDoNo, ConfiguracaoPrimeiraFiada configuracao, ResultadoDaEdicaoDoNo resultado)
        {
            var paredes = ParedesDoComando.TentarLer(documento, paredesDoNo, configuracao, out var avisos);
            if (paredes == null)
                resultado.Erro = "as paredes do nó não puderam ser lidas. " + string.Join(" ", avisos);
            return paredes;
        }
    }
}
