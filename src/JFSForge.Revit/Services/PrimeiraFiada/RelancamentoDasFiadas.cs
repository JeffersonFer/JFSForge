using Autodesk.Revit.DB;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>Uma fiada refeita: o lançamento, as juntas variáveis das paredes processadas e se alguma linha não fechou.</summary>
    internal sealed record FiadaRelancada(
        ResultadoDoLancamento Lancamento,
        IReadOnlyDictionary<string, List<TrechoComJuntaVariavel>> JuntasVariaveisPorParede,
        bool LinhaIncompleta);

    /// <summary>
    /// Apagar e lançar de novo uma fiada das paredes processadas, numa transação curta: o mesmo para a Edição (D20), a 1ª
    /// Fiada em sequência (D21) e a Edição de nós (D23). Chamar dentro de um TransactionGroup, fora de qualquer Transaction.
    /// </summary>
    internal static class RelancamentoDasFiadas
    {
        public static string AvisoDeLinhaIncompleta(string fiada)
            => $"{fiada}: a linha não fechou nem com juntas variáveis; lançadas só as partes que fecharam.";

        /// <summary>1ª fiada já planejada: apaga a 1ª das processadas e lança a do plano.</summary>
        public static FiadaRelancada Primeira(Document documento, ParedesDoComando paredes, PlanoDaPrimeiraFiada plano, BlocosLidos primeiraFiada,
                                              string nomeDaTransacao)
        {
            var ids = paredes.IdsProcessados;
            var juntas = PlanejamentoDasFiadas.SoDasProcessadas(plano.JuntasVariaveisPorParede(), ids);
            var incompleta = plano.Linhas.Any(linha => linha.Linha.Paredes.Any(ids.Contains) && !linha.PrimeiraFiada.Completa);

            using var transacao = new Transaction(documento, nomeDaTransacao);
            transacao.Start();
            paredes.Apagar(primeiraFiada.DasParedes(ids));
            var lancamento = LancadorDeBlocos.Lancar(documento, plano, paredes.ProcessadasPorId, paredes.Configuracao, incluirSegundaFiadaPrevista: false);
            transacao.Commit();

            return new FiadaRelancada(lancamento, juntas, incompleta);
        }

        /// <summary>
        /// 2ª fiada sobre a 1ª que está no modelo (D13/D18): planeja, apaga a 2ª das processadas e lança.
        /// <paramref name="marcarForaDoModulo"/>: pinta de vermelho, na mesma transação, as que ficaram com juntas variáveis.
        /// </summary>
        public static FiadaRelancada Segunda(Document documento, ParedesDoComando paredes, BlocosLidos primeiraFiada, string nomeDaTransacao,
                                             bool marcarForaDoModulo = false)
        {
            var ids = paredes.IdsProcessados;
            var segundaFiada = paredes.BlocosDaFiada(2);
            var plano = PlanejamentoDasFiadas.PlanejarSegunda(paredes, primeiraFiada);
            var juntas = PlanejamentoDasFiadas.SoDasProcessadas(plano.JuntasVariaveisPorParede(), ids);
            var incompleta = plano.Linhas.Any(linha => linha.Linha.Paredes.Any(ids.Contains) && !linha.SegundaFiada.Completa);

            using var transacao = new Transaction(documento, nomeDaTransacao);
            transacao.Start();
            paredes.Apagar(segundaFiada.DasParedes(ids));
            var lancamento = LancadorDeBlocos.LancarSegundaFiada(documento, plano.Linhas.Select(linha => linha.SegundaFiada), paredes.ProcessadasPorId, paredes.Configuracao);
            if (marcarForaDoModulo)
                MarcadorDeParedesForaDoModulo.Marcar(documento, documento.ActiveView, paredes.Processadas, juntas, desmarcarAsQueFecham: false);
            transacao.Commit();

            return new FiadaRelancada(lancamento, juntas, incompleta);
        }

        /// <summary>
        /// Lança a 2ª fiada definitiva defasada sobre a 1ª recém-lançada nas paredes dadas e devolve o texto para o resumo
        /// (os botões "1ª + 2ª", todas juntas e sequenciais, caem aqui). Chamar dentro de um TransactionGroup, com a 1ª comitada.
        /// </summary>
        public static string SegundaSobreAsLancadas(Document documento, IEnumerable<Wall> paredesLancadas, ConfiguracaoPrimeiraFiada configuracao)
        {
            var paredes = ParedesDoComando.TentarLer(documento, paredesLancadas.ToList(), configuracao, out var avisos);
            if (paredes == null)
                return "A 2ª fiada não foi lançada: " + string.Join(" ", avisos);

            var relancada = Segunda(documento, paredes, paredes.BlocosDaFiada(1), "2ª fiada", marcarForaDoModulo: true);

            var texto = $"Blocos criados na 2ª fiada: {relancada.Lancamento.BlocosNaSegundaFiada}";
            if (relancada.JuntasVariaveisPorParede.Count > 0)
                texto += $"\n{relancada.JuntasVariaveisPorParede.Count} parede(s) com juntas variáveis na 2ª fiada, marcadas de vermelho.";
            if (relancada.Lancamento.Avisos.Count > 0)
                texto += "\n\n" + string.Join("\n", relancada.Lancamento.Avisos);
            return texto;
        }
    }
}
