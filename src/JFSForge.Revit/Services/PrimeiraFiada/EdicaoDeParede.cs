using Autodesk.Revit.DB;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>Que fiadas o comando Edição refaz em cada parede (D20).</summary>
    internal enum FiadasDaEdicao
    {
        Primeira,
        Segunda,
        PrimeiraESegunda,
    }

    /// <summary>O que aconteceu com uma parede no comando Edição, para o resumo do fim.</summary>
    internal sealed class ResultadoDaEdicaoDaParede
    {
        public ResultadoDaEdicaoDaParede(Wall parede) => Parede = parede;

        public Wall Parede { get; }

        public string ParedeId => Parede.Id.ToString();

        public int BlocosNaPrimeira { get; set; }

        public int BlocosNaSegunda { get; set; }

        /// <summary>Trechos com juntas variáveis na 1ª fiada refeita (vazio se fechou no módulo ou não foi refeita).</summary>
        public List<TrechoComJuntaVariavel> JuntasVariaveisNaPrimeira { get; } = new();

        /// <summary>Trechos com juntas variáveis na 2ª fiada refeita.</summary>
        public List<TrechoComJuntaVariavel> JuntasVariaveisNaSegunda { get; } = new();

        public bool ForaDoModulo => JuntasVariaveisNaPrimeira.Count > 0 || JuntasVariaveisNaSegunda.Count > 0;

        public List<string> Avisos { get; } = new();

        /// <summary>Cálculo da 1ª fiada desta parede e as paredes lidas para ele (para o relatório detalhado); null se não refez a 1ª.</summary>
        public PlanoDaPrimeiraFiada? PlanoDaPrimeira { get; set; }

        public ParedesDoComando? ParedesDaPrimeira { get; set; }

        /// <summary>Motivo de a parede não ter sido processada (ou de a 2ª não ter sido feita); null se deu tudo certo.</summary>
        public string? Erro { get; set; }
    }

    /// <summary>
    /// Refaz a 1ª e/ou a 2ª fiada de UMA parede, sem diálogos (D20): lê a parede e as vizinhas, apaga os blocos dela na fiada
    /// e lança de novo. Os blocos das vizinhas (inclusive as que a Edição acabou de fazer) decidem os encontros (D5).
    /// Abre e confirma as próprias transações: chamar dentro de um TransactionGroup, fora de qualquer Transaction.
    /// </summary>
    internal static class EdicaoDeParede
    {
        /// <param name="avisarSegundaAntiga">Refazendo só a 1ª, avisar que a 2ª que já existia ficou (false quando o comando vai refazer a 2ª depois).</param>
        public static ResultadoDaEdicaoDaParede Processar(Document documento, Wall parede, ConfiguracaoPrimeiraFiada configuracao, FiadasDaEdicao fiadas,
                                                         bool avisarSegundaAntiga = true, IReadOnlyList<CopiaDeGrupo>? copias = null)
        {
            var resultado = new ResultadoDaEdicaoDaParede(parede);
            try
            {
                if (fiadas != FiadasDaEdicao.Segunda && !RefazerPrimeira(documento, parede, configuracao, resultado, avisarSegundaAntiga: avisarSegundaAntiga && fiadas == FiadasDaEdicao.Primeira, copias))
                    return resultado;

                if (fiadas != FiadasDaEdicao.Primeira)
                    RefazerSegunda(documento, parede, configuracao, resultado);
            }
            catch (Exception erro)
            {
                resultado.Erro = $"erro inesperado: {erro.Message}";
            }

            return resultado;
        }

        private static bool RefazerPrimeira(Document documento, Wall parede, ConfiguracaoPrimeiraFiada configuracao, ResultadoDaEdicaoDaParede resultado, bool avisarSegundaAntiga,
                                            IReadOnlyList<CopiaDeGrupo>? copias)
        {
            // Parede de grupo: as cópias entram como vizinhas para o cálculo ver os nós delas (os blocos que já estão em volta
            // de qualquer parede do grupo valem para o grupo todo).
            var paredesDasCopias = (copias ?? Array.Empty<CopiaDeGrupo>())
                .Select(copia => documento.GetElement(new ElementId(long.Parse(copia.CopiaId))) as Wall).OfType<Wall>().ToList();
            var paredes = paredesDasCopias.Count == 0 ? Ler(documento, parede, configuracao, resultado) : Ler(documento, new[] { parede }.Concat(paredesDasCopias).ToList(), configuracao, resultado);
            if (paredes == null)
                return false;
            if (paredesDasCopias.Count > 0)
                paredes.TornarVizinhas(copias!.Select(copia => copia.CopiaId).ToHashSet());

            var primeiraFiada = paredes.BlocosDaFiada(1);
            var plano = PlanejamentoDasFiadas.PlanejarPrimeira(paredes, primeiraFiada, copias: copias);
            resultado.PlanoDaPrimeira = plano;
            resultado.ParedesDaPrimeira = paredes;
            var segundaAntiga = avisarSegundaAntiga && paredes.BlocosDaFiada(2).DasParedes(paredes.IdsProcessados).Any();

            var relancada = RelancamentoDasFiadas.Primeira(documento, paredes, plano, primeiraFiada, "Edição: 1ª fiada");
            resultado.JuntasVariaveisNaPrimeira.AddRange(relancada.JuntasVariaveisPorParede.SelectMany(item => item.Value));
            if (relancada.LinhaIncompleta)
                resultado.Avisos.Add(RelancamentoDasFiadas.AvisoDeLinhaIncompleta("1ª fiada"));
            if (segundaAntiga)
                resultado.Avisos.Add("a 2ª fiada que já existia foi mantida: refaça a 2ª se a 1ª mudou.");

            resultado.BlocosNaPrimeira = relancada.Lancamento.BlocosNaPrimeiraFiada;
            resultado.Avisos.AddRange(relancada.Lancamento.Avisos);
            return true;
        }

        private static void RefazerSegunda(Document documento, Wall parede, ConfiguracaoPrimeiraFiada configuracao, ResultadoDaEdicaoDaParede resultado)
        {
            // Lida de novo: a 1ª fiada pode ter acabado de ser refeita.
            var paredes = Ler(documento, parede, configuracao, resultado);
            if (paredes == null)
                return;

            var primeiraFiada = paredes.BlocosDaFiada(1);
            if (!primeiraFiada.DasParedes(paredes.IdsProcessados).Any())
            {
                resultado.Erro = "não tem 1ª fiada para gerar a 2ª (escolha 1ª ou 1ª + 2ª).";
                return;
            }

            var relancada = RelancamentoDasFiadas.Segunda(documento, paredes, primeiraFiada, "Edição: 2ª fiada");
            resultado.JuntasVariaveisNaSegunda.AddRange(relancada.JuntasVariaveisPorParede.SelectMany(item => item.Value));
            if (relancada.LinhaIncompleta)
                resultado.Avisos.Add(RelancamentoDasFiadas.AvisoDeLinhaIncompleta("2ª fiada"));

            resultado.BlocosNaSegunda = relancada.Lancamento.BlocosNaSegundaFiada;
            resultado.Avisos.AddRange(relancada.Lancamento.Avisos);
        }

        private static ParedesDoComando? Ler(Document documento, Wall parede, ConfiguracaoPrimeiraFiada configuracao, ResultadoDaEdicaoDaParede resultado)
            => Ler(documento, new[] { parede }, configuracao, resultado);

        private static ParedesDoComando? Ler(Document documento, IReadOnlyList<Wall> lidas, ConfiguracaoPrimeiraFiada configuracao, ResultadoDaEdicaoDaParede resultado)
        {
            var paredes = ParedesDoComando.TentarLer(documento, lidas, configuracao, out var avisos);
            if (paredes == null)
                resultado.Erro = "não pôde ser lida. " + string.Join(" ", avisos);
            return paredes;
        }
    }
}
