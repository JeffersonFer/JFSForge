using JFSForge.Core.PrimeiraFiada.Configuracao;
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

        private static IEnumerable<AvaliacaoDoBatente> Avaliar(Candidato candidato, ConfiguracaoPrimeiraFiada configuracao)
        {
            foreach (var batente in PosicaoNoTrecho.Batentes(candidato))
            {
                if (batente.Encontro == EncontroComOBatente.VaoPertoDoNo)
                    continue;

                var peca = batente.IndiceDaPeca is { } indice ? candidato.Pecas[indice] : null;
                var nome = $"batente da {batente.Vao.Tipo.ToString().ToLowerInvariant()} em {batente.PosicaoCm:0.#} cm";
                var (custo, problema) = AvaliarBatente(batente.Encontro, peca, batente.SobraForaCm, nome, candidato.Segmento.Linha, configuracao, candidato.Segmento.AlgumaPontaLivre);

                if (custo > 0 || problema != null)
                    yield return new AvaliacaoDoBatente(custo, problema);
            }
        }

        /// <summary>
        /// O que a regra cobra de um batente medido (<see cref="MedicaoDeBatentes"/>): o custo e, se ele estiver fora da regra,
        /// o problema (null = dentro da regra). Também usado pela 2ª fiada defasada para saber se a defasagem quebrou o batente.
        /// </summary>
        public static (double custo, string? problema) AvaliarBatente(EncontroComOBatente encontro, PecaDaLinha? peca, double sobraForaCm,
                                                                      string nomeDoBatente, LinhaDeBlocos linha, ConfiguracaoPrimeiraFiada configuracao,
                                                                      bool temPontaLivre = false)
        {
            var tabela = linha.CustoDasPecas;
            var custoRuim = linha.Pesos.PecaRuimNoBatente;

            switch (encontro)
            {
                case EncontroComOBatente.VaoPertoDoNo:
                    return (0, null);

                case EncontroComOBatente.Afastado:
                    return (custoRuim, $"bloco a {sobraForaCm:0.#} cm do {nomeDoBatente} (deve facear ou atravessar)");

                case EncontroComOBatente.Faceando:
                    return peca != null && tabela.Da(peca).NoBatente == null
                        ? (custoRuim, $"peça de {peca.ComprimentoCm} faceando o {nomeDoBatente}")
                        : (0, null);

                default: // Atravessando
                    if (peca == null)
                        return (0, null);

                    var sobra = PecaParaASobra(sobraForaCm, linha, configuracao, temPontaLivre);
                    if (sobra == null)
                        return (custoRuim, $"sobra de {sobraForaCm:0.#} cm no {nomeDoBatente} não vira uma peça boa (19, 34 ou 39)");

                    var custoDaSobra = tabela.Da(sobra.Value.peca).SobraNoBatente ?? 0;
                    return sobra.Value.juntaNaFaixaIdeal
                        ? (custoDaSobra, null)
                        : (custoDaSobra + linha.Pesos.JuntaForaDaFaixaIdeal,
                           $"sobra de {sobraForaCm:0.#} cm no {nomeDoBatente} vira {sobra.Value.peca.ComprimentoCm} com junta de {sobra.Value.juntaCm:0.#} cm (fora da faixa ideal)");
            }
        }

        /// <summary>
        /// A peça que o compatibilizador deixaria na sobra (ele a encosta no batente e a diferença vai para a junta de fora,
        /// que fica com junta + sobra − peça). Primeiro as que deixam a junta na faixa ideal; senão, na faixa aceita (último
        /// caso, paga "junta fora da faixa ideal"). Entre as possíveis, a de menor custo como sobra. Null se nenhuma serve.
        /// </summary>
        public static (PecaDaLinha peca, double juntaCm, bool juntaNaFaixaIdeal)? PecaParaASobra(double sobraCm, LinhaDeBlocos linha, ConfiguracaoPrimeiraFiada configuracao, bool temPontaLivre = false)
        {
            var opcoes = configuracao.ForaDoModulo;
            var possiveis = linha.PecasNoTrecho(temPontaLivre)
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
