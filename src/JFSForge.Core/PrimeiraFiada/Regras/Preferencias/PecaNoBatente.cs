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
        public string Descricao => "No batente de porta ou janela, por fora, sobra sempre 39, 34 ou 19 (54 muito raro, 4 e 9 nunca), inteira ou depois do recorte.";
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
                if (batente.Encontro == EncontroComOBatente.VaoPertoDoNo || batente.IndiceDaPeca is not { } indice)
                    continue;

                var nomeDoBatente = $"batente da {batente.Vao.Tipo.ToString().ToLowerInvariant()} em {batente.PosicaoCm:0.#} cm";

                if (batente.Encontro == EncontroComOBatente.Faceando)
                {
                    var peca = candidato.Pecas[indice];
                    if (tabela.Da(peca).NoBatente == null)
                        yield return new AvaliacaoDoBatente(custoRuim, $"peça de {peca.ComprimentoCm} faceando o {nomeDoBatente}");
                    continue;
                }

                var pecaDaSobra = PecaParaASobra(batente.SobraForaCm, linha, configuracao);
                if (pecaDaSobra == null)
                    yield return new AvaliacaoDoBatente(custoRuim, $"sobra de {batente.SobraForaCm:0.#} cm no {nomeDoBatente} não vira 19, 34 ou 39");
                else
                    yield return new AvaliacaoDoBatente(tabela.Da(pecaDaSobra).NoBatente ?? 0, null);
            }
        }

        /// <summary>
        /// A peça permitida no batente que o recorte deixaria na sobra: a diferença (sobra − peça) vai para a junta ao lado
        /// e precisa deixá-la na faixa ideal. Entre as possíveis, a de menor custo no batente. Null se nenhuma serve.
        /// </summary>
        public static PecaDaLinha? PecaParaASobra(double sobraCm, LinhaDeBlocos linha, Configuracao.ConfiguracaoPrimeiraFiada configuracao)
        {
            var junta = linha.JuntaCm;
            var menorDiferenca = configuracao.ForaDoModulo.JuntaMinimaIdealCm - junta;
            var maiorDiferenca = configuracao.ForaDoModulo.JuntaMaximaIdealCm - junta;

            return linha.Pecas
                .Where(peca => linha.CustoDasPecas.Da(peca).NoBatente != null)
                .Where(peca => sobraCm - peca.ComprimentoCm >= menorDiferenca - 1e-6 && sobraCm - peca.ComprimentoCm <= maiorDiferenca + 1e-6)
                .OrderBy(peca => linha.CustoDasPecas.Da(peca).NoBatente)
                .FirstOrDefault();
        }
    }
}
