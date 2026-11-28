using JFSForge.Core.PrimeiraFiada.Aberturas;
using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Core.PrimeiraFiada.Regras.Preferencias
{
    /// <summary>
    /// Batente de porta ou janela (D17): do lado de fora sobra sempre uma peça boa — 39, 34 ou 19 (54 muito raro), nunca
    /// 4 ou 9. Vale a coluna "No batente" da tabela, tanto para a peça inteira faceando (a junta no batente) quanto para a
    /// sobra de uma peça que atravessa o batente (o recorte deixa ali a peça da sobra).
    /// </summary>
    /// <remarks>
    /// O custo da peça inteira faceando já entra em <see cref="CustoDasPecasNoTrecho"/> (o batente é um lugar da peça);
    /// esta regra cobra a sobra de quem atravessa e o batente fora da regra (<see cref="PesosDaLinha.PecaRuimNoBatente"/>).
    /// A sobra vira uma peça quando a diferença cabe na junta ao lado dela, dentro da faixa ideal da configuração
    /// (0,5 a 2 cm). Vão colado no nó (zona menor que meio bloco + junta) fica de fora: ali valem compensadores.
    /// </remarks>
    public sealed class PecaNoBatente : IRegraDeModulacao
    {
        public const string IdDaRegra = "peca-no-batente";

        public string Id => IdDaRegra;
        public string Nome => "Peça no batente";
        public string Descricao => "Por fora do batente: bloco inteiro faceando (39 ou 34; 54 raro) ou atravessando de modo que o recorte deixe 19, 34 ou 39. Nunca 19, 4 ou 9 inteiros no batente.";
        public TipoDeRegra Tipo => TipoDeRegra.Preferencia;
        public double PesoDeFabrica => 1;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            if (!candidato.Segmento.TemVaos)
                return ResultadoDeRegra.Ok;

            var custo = 0.0;
            var motivos = new List<string>();

            foreach (var avaliacao in Avaliar(candidato, contexto.Configuracao))
            {
                custo += avaliacao.Custo;
                if (avaliacao.Problema != null)
                    motivos.Add(avaliacao.Problema);
            }

            return ResultadoDeRegra.Custar(custo, motivos.Count > 0 ? string.Join("; ", motivos) : null);
        }

        private readonly record struct AvaliacaoDoBatente(double Custo, string? Problema);

        private static IEnumerable<AvaliacaoDoBatente> Avaliar(Candidato candidato, Configuracao.ConfiguracaoPrimeiraFiada configuracao)
        {
            var linha = candidato.Segmento.Linha;
            var tabela = linha.CustoDasPecas;
            var custoRuim = linha.Pesos.PecaRuimNoBatente;

            foreach (var batente in PosicaoNoTrecho.Batentes(candidato))
            {
                if (batente.Encontro == EncontroComOBatente.VaoPertoDoNo)
                    continue;

                var nomeDoBatente = $"batente da {batente.Vao.Tipo.ToString().ToLowerInvariant()} em {batente.PosicaoCm:0.#} cm";

                if (batente.Encontro == EncontroComOBatente.Afastado)
                {
                    yield return new AvaliacaoDoBatente(custoRuim, $"bloco a {batente.SobraForaCm:0.#} cm do {nomeDoBatente} (deve facear ou atravessar)");
                    continue;
                }

                if (batente.IndiceDaPeca is not { } indice)
                    continue;

                if (batente.Encontro == EncontroComOBatente.Faceando)
                {
                    var peca = candidato.Pecas[indice];
                    if (tabela.Da(peca).NoBatente == null)
                        yield return new AvaliacaoDoBatente(custoRuim, $"peça de {peca.ComprimentoCm} faceando o {nomeDoBatente}");
                    continue;
                }

                var sobra = PecaParaASobra(batente.SobraForaCm, linha, configuracao);
                if (sobra == null)
                    yield return new AvaliacaoDoBatente(custoRuim, $"sobra de {batente.SobraForaCm:0.#} cm no {nomeDoBatente} não vira uma peça boa (19, 34 ou 39)");
                else if (sobra.Value.juntaNaFaixaIdeal)
                    yield return new AvaliacaoDoBatente(tabela.Da(sobra.Value.peca).SobraNoBatente ?? 0, null);
                else
                    yield return new AvaliacaoDoBatente((tabela.Da(sobra.Value.peca).SobraNoBatente ?? 0) + linha.Pesos.JuntaForaDaFaixaIdeal,
                                                        $"sobra de {batente.SobraForaCm:0.#} cm no {nomeDoBatente} vira {sobra.Value.peca.ComprimentoCm} com junta de {sobra.Value.juntaCm:0.#} cm (fora da faixa ideal)");
            }
        }

        /// <summary>
        /// A peça que o compatibilizador deixaria na sobra (ele a encosta no batente e a diferença vai para a junta de fora,
        /// que fica com junta + sobra − peça). Primeiro as que deixam a junta na faixa ideal; senão, na faixa aceita (último
        /// caso, paga "junta fora da faixa ideal"). Entre as possíveis, a de menor custo como sobra. Null se nenhuma serve.
        /// </summary>
        public static (PecaDaLinha peca, double juntaCm, bool juntaNaFaixaIdeal)? PecaParaASobra(double sobraCm, LinhaDeBlocos linha, Configuracao.ConfiguracaoPrimeiraFiada configuracao)
        {
            var opcoes = configuracao.ForaDoModulo;
            var possiveis = linha.Pecas
                .Where(peca => linha.CustoDasPecas.Da(peca).SobraNoBatente != null)
                .Select(peca => (peca, juntaCm: linha.JuntaCm + sobraCm - peca.ComprimentoCm))
                .Where(item => opcoes.JuntaAceita(item.juntaCm))
                .Select(item => (item.peca, item.juntaCm, juntaNaFaixaIdeal: opcoes.JuntaNaFaixaIdeal(item.juntaCm)))
                .OrderByDescending(item => item.juntaNaFaixaIdeal)
                .ThenBy(item => linha.CustoDasPecas.Da(item.peca).SobraNoBatente)
                .ToList();

            return possiveis.Count == 0 ? null : possiveis[0];
        }
    }
}
