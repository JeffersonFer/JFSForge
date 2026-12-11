using JFSForge.Core.PrimeiraFiada.Configuracao;

namespace JFSForge.Core.PrimeiraFiada.Completar
{
    /// <summary>O que o autocompletar faz com uma parede: completa com esta pilha, ou pula pelo motivo dado.</summary>
    public sealed record DecisaoDoAutocompletar(bool Completa, IReadOnlyList<FiadaComposta> Pilha, string? Motivo)
    {
        /// <summary>
        /// Autocompletar (docs/autocompletar.md): só completa a parede em que <b>as fiadas batem</b> — o detector do
        /// completar não dá alerta. Usa a pilha semeada (a mesma que a janela mostraria, sem edição). Alerta = qualquer
        /// interferência entrando na parede, sobra que não dá bloco, ou pilha que não fecha na altura.
        /// </summary>
        /// <param name="interferencias">Interferências detectadas nesta parede (laje, patamar…).</param>
        public static DecisaoDoAutocompletar Avaliar(
            CalculoDasFiadas calculo, IReadOnlyList<Interferencia> interferencias, ConfiguracaoPrimeiraFiada configuracao, double juntaCm)
        {
            if (interferencias.Count > 0)
            {
                var descricao = string.Join("; ", interferencias.Select(i =>
                    $"{(i.Tipo == TipoDeInterferencia.Laje ? "laje" : "patamar")} entrando a {i.BaseCm:0} cm"));
                return Pula($"{descricao} — complete à mão para decidir cortar ou nascer.");
            }
            if (calculo.Problema != null)
                return Pula($"{calculo.Problema} — complete à mão.");

            var pilha = ComposicaoDeFiadas.Semear(calculo);
            if (!configuracao.CompletarFiadas.ConsiderarBlocoDe11)
                pilha = pilha.Select(fiada => fiada.Tipo == TipoDeFiada.Bloco11
                    ? new FiadaComposta(TipoDeFiada.Custom, configuracao.CompletarFiadas.AlturaDoBlocoEspecialCm)
                    : fiada).ToList();

            if (pilha.Count <= 2)
                return Pula("a parede só tem altura para a 1ª e a 2ª fiada — nada a completar.");

            var conta = ComposicaoDeFiadas.Reconciliar(pilha, calculo.AlturaDaParedeCm, configuracao, juntaCm);
            if (conta.Estado != EstadoDaPilha.Bate)
                return Pula($"a pilha {(conta.Estado == EstadoDaPilha.Falta ? "não chega" : "passa")} do topo ({conta.DiffCm:+0.#;-0.#} cm) — ajuste à mão.");

            return new DecisaoDoAutocompletar(true, pilha, null);
        }

        private static DecisaoDoAutocompletar Pula(string motivo) =>
            new(false, Array.Empty<FiadaComposta>(), char.ToUpperInvariant(motivo[0]) + motivo[1..]);
    }
}
