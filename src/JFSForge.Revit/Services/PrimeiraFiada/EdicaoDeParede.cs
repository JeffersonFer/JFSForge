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
        public static ResultadoDaEdicaoDaParede Processar(Document documento, Wall parede, ConfiguracaoPrimeiraFiada configuracao, FiadasDaEdicao fiadas)
        {
            var resultado = new ResultadoDaEdicaoDaParede(parede);
            try
            {
                if (fiadas != FiadasDaEdicao.Segunda && !RefazerPrimeira(documento, parede, configuracao, resultado, avisarSegundaAntiga: fiadas == FiadasDaEdicao.Primeira))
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

        private static bool RefazerPrimeira(Document documento, Wall parede, ConfiguracaoPrimeiraFiada configuracao, ResultadoDaEdicaoDaParede resultado, bool avisarSegundaAntiga)
        {
            var paredes = Ler(documento, parede, configuracao, resultado);
            if (paredes == null)
                return false;

            var ids = paredes.IdsProcessados;
            var primeiraFiada = paredes.BlocosDaFiada(1);
            var plano = PlanejamentoDasFiadas.PlanejarPrimeira(paredes, primeiraFiada);

            resultado.JuntasVariaveisNaPrimeira.AddRange(PlanejamentoDasFiadas.SoDasProcessadas(plano.JuntasVariaveisPorParede(), ids).SelectMany(item => item.Value));
            if (plano.Linhas.Any(linha => linha.Linha.Paredes.Any(ids.Contains) && !linha.PrimeiraFiada.Completa))
                resultado.Avisos.Add("1ª fiada: a linha não fechou nem com juntas variáveis; lançadas só as partes que fecharam.");
            if (avisarSegundaAntiga && paredes.BlocosDaFiada(2).DasParedes(ids).Any())
                resultado.Avisos.Add("a 2ª fiada que já existia foi mantida: refaça a 2ª se a 1ª mudou.");

            using var transacao = new Transaction(documento, "Edição: 1ª fiada");
            transacao.Start();
            paredes.Apagar(primeiraFiada.DasParedes(ids));
            var lancamento = LancadorDeBlocos.Lancar(documento, plano, paredes.ProcessadasPorId, configuracao, incluirSegundaFiadaPrevista: false);
            transacao.Commit();

            resultado.BlocosNaPrimeira = lancamento.BlocosNaPrimeiraFiada;
            resultado.Avisos.AddRange(lancamento.Avisos);
            return true;
        }

        private static void RefazerSegunda(Document documento, Wall parede, ConfiguracaoPrimeiraFiada configuracao, ResultadoDaEdicaoDaParede resultado)
        {
            // Lida de novo: a 1ª fiada pode ter acabado de ser refeita.
            var paredes = Ler(documento, parede, configuracao, resultado);
            if (paredes == null)
                return;

            var ids = paredes.IdsProcessados;
            var primeiraFiada = paredes.BlocosDaFiada(1);
            if (!primeiraFiada.DasParedes(ids).Any())
            {
                resultado.Erro = "não tem 1ª fiada para gerar a 2ª (escolha 1ª ou 1ª + 2ª).";
                return;
            }

            var segundaFiada = paredes.BlocosDaFiada(2);
            var plano = PlanejamentoDasFiadas.PlanejarSegunda(paredes, primeiraFiada);
            resultado.JuntasVariaveisNaSegunda.AddRange(PlanejamentoDasFiadas.SoDasProcessadas(plano.JuntasVariaveisPorParede(), ids).SelectMany(item => item.Value));
            if (plano.Linhas.Any(linha => linha.Linha.Paredes.Any(ids.Contains) && !linha.SegundaFiada.Completa))
                resultado.Avisos.Add("2ª fiada: a linha não fechou nem com juntas variáveis; lançadas só as partes que fecharam.");

            using var transacao = new Transaction(documento, "Edição: 2ª fiada");
            transacao.Start();
            paredes.Apagar(segundaFiada.DasParedes(ids));
            var lancamento = LancadorDeBlocos.LancarSegundaFiada(documento, plano.Linhas.Select(linha => linha.SegundaFiada), paredes.ProcessadasPorId, configuracao);
            transacao.Commit();

            resultado.BlocosNaSegunda = lancamento.BlocosNaSegundaFiada;
            resultado.Avisos.AddRange(lancamento.Avisos);
        }

        private static ParedesDoComando? Ler(Document documento, Wall parede, ConfiguracaoPrimeiraFiada configuracao, ResultadoDaEdicaoDaParede resultado)
        {
            var paredes = ParedesDoComando.TentarLer(documento, new[] { parede }, configuracao, out var avisos);
            if (paredes == null)
                resultado.Erro = "não pôde ser lida. " + string.Join(" ", avisos);
            return paredes;
        }
    }
}
