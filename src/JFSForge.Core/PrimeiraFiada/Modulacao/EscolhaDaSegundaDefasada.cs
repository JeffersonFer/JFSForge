using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Regras;
using JFSForge.Core.PrimeiraFiada.Regras.Amarracao;

namespace JFSForge.Core.PrimeiraFiada.Modulacao
{
    /// <summary>
    /// Escolhe a 2ª fiada defasada de uma linha (D18): testa a defasagem para os dois lados e fica, por trecho ou para a
    /// parede inteira (configuração), com o lado de menor custo (regras + amarração com a 1ª). Guarda os trechos já
    /// montados: a escolha da 1ª chama isto muitas vezes com 1ª fiadas parecidas.
    /// </summary>
    public sealed class EscolhaDaSegundaDefasada
    {
        private readonly SegmentosDaFiada segunda;
        private readonly ConfiguracaoPrimeiraFiada configuracao;
        private readonly CacheDeModulacao cache;
        private readonly Dictionary<SegmentoDeModulacao, PreenchedorDeZonas> preenchedores = new();

        /// <param name="cache">Cache do planejamento: guarda os trechos defasados e as zonas entre as várias tentativas.</param>
        public EscolhaDaSegundaDefasada(SegmentosDaFiada segunda, ConfiguracaoPrimeiraFiada configuracao, CacheDeModulacao cache)
        {
            this.cache = cache;
            this.segunda = segunda;
            this.configuracao = configuracao;
        }

        /// <summary>A 2ª fiada escolhida e a amarração dela com a 1ª.</summary>
        public sealed record Escolhida(FiadaModulada Fiada, double CustoDeAmarracao, IReadOnlyList<string> MotivosDeAmarracao, IReadOnlyList<string> Lados);

        public Escolhida Escolher(IReadOnlyList<PecaDaPrimeira> primeira, IReadOnlyList<double> juntasDaPrimeira)
        {
            var defasagem = segunda.Blocos.Limites.DefasagemDaSegundaFiadaCm;
            var lados = new[] { +1, -1 };

            var porLado = lados.ToDictionary(lado => lado, lado => segunda.Segmentos
                .Select(posicionado => MelhorVariante(posicionado, primeira, lado * defasagem, juntasDaPrimeira))
                .ToList());

            IReadOnlyList<int> ladoDeCadaTrecho;
            if (configuracao.SegundaFiada.Direcao == DirecaoDaDefasagem.ParedeInteira)
            {
                var melhorLado = lados.OrderBy(lado => CustoDaFiada(Enumerable.Repeat(lado, segunda.Segmentos.Count).ToList(), porLado, juntasDaPrimeira)).First();
                ladoDeCadaTrecho = Enumerable.Repeat(melhorLado, segunda.Segmentos.Count).ToList();
            }
            else
            {
                ladoDeCadaTrecho = segunda.Segmentos
                    .Select((posicionado, indice) => lados.OrderBy(lado => CustoDoTrecho(posicionado, porLado[lado][indice], juntasDaPrimeira)).First())
                    .ToList();
            }

            var resultados = ladoDeCadaTrecho.Select((lado, indice) => porLado[lado][indice]).ToList();
            var fiada = ModuladorDeLinha.Montar(segunda, resultados, resultados.Select(resultado => resultado.Escolhido).ToList());
            var (custoDeAmarracao, motivos) = RegistroDeRegrasDeAmarracao.Avaliar(new ContextoDeAmarracao(segunda.Blocos, juntasDaPrimeira, fiada.Juntas(), configuracao));
            var descricaoDosLados = ladoDeCadaTrecho.Select(lado => lado > 0 ? "→" : "←").ToList();

            return new Escolhida(fiada, custoDeAmarracao, motivos, descricaoDosLados);
        }

        private double CustoDaFiada(IReadOnlyList<int> lados, Dictionary<int, List<ResultadoDaModulacao>> porLado, IReadOnlyList<double> juntasDaPrimeira)
        {
            var resultados = lados.Select((lado, indice) => porLado[lado][indice]).ToList();
            var fiada = ModuladorDeLinha.Montar(segunda, resultados, resultados.Select(resultado => resultado.Escolhido).ToList());
            var (custoDeAmarracao, _) = RegistroDeRegrasDeAmarracao.Avaliar(new ContextoDeAmarracao(segunda.Blocos, juntasDaPrimeira, fiada.Juntas(), configuracao));
            return fiada.CustoTotal + custoDeAmarracao;
        }

        /// <summary>Custo do trecho sozinho: regras + amarração das juntas dele com as da 1ª.</summary>
        private double CustoDoTrecho(SegmentoPosicionado posicionado, ResultadoDaModulacao resultado, IReadOnlyList<double> juntasDaPrimeira)
        {
            if (resultado.Escolhido == null)
                return ModuladorDeLinha.CustoDeSegmentoSemModulacao;

            var juntas = JuntasNaLinha(posicionado, resultado.Escolhido.Candidato);
            var (custoDeAmarracao, _) = RegistroDeRegrasDeAmarracao.Avaliar(new ContextoDeAmarracao(segunda.Blocos, juntasDaPrimeira, juntas, configuracao));
            return resultado.Escolhido.CustoTotal + custoDeAmarracao;
        }

        /// <summary>Centro de cada junta entre peças do trecho, na coordenada da linha (as que somem num vão não contam).</summary>
        private static List<double> JuntasNaLinha(SegmentoPosicionado posicionado, Candidato candidato)
        {
            var pecas = candidato.Posicionadas();
            var junta = posicionado.Segmento.Linha.JuntaCm;
            var juntas = new List<double>();

            for (var indice = 1; indice < pecas.Count; indice++)
            {
                var centro = (pecas[indice - 1].FimCm + pecas[indice].InicioCm) / 2;
                if (!posicionado.Segmento.Vaos.Any(vao => vao.SomeNoRecorte(centro, centro, junta)))
                    juntas.Add(posicionado.InicioNaLinhaCm + centro);
            }

            return juntas;
        }

        /// <summary>
        /// O trecho defasado para um lado, montado de dois jeitos — acertando os batentes que a defasagem quebrou e com a 1ª
        /// deslocada atravessando os batentes — e fica o de menor custo (regras + amarração com a 1ª). A junta a prumo custa
        /// muito mais que o batente fora do lugar: o acerto do batente só vence quando não quebra a defasagem
        /// (docs/segunda-fiada-com-aberturas.md). Se nenhum fecha, o trecho é modulado do zero, com aviso.
        /// </summary>
        private ResultadoDaModulacao MelhorVariante(SegmentoPosicionado posicionado, IReadOnlyList<PecaDaPrimeira> primeira, double deslocamento,
                                                    IReadOnlyList<double> juntasDaPrimeira)
        {
            var variantes = new[] { true, false }
                .Select(acertarBatentes => Resultado(posicionado, primeira, deslocamento, acertarBatentes))
                .OfType<ResultadoDaModulacao>()
                .ToList();
            if (variantes.Count == 0)
                return cache.Modular(posicionado.Segmento).ComAviso($"{posicionado.Segmento.Descricao}: não foi possível defasar a 1ª; trecho modulado do zero.");
            return variantes.OrderBy(variante => CustoDoTrecho(posicionado, variante, juntasDaPrimeira)).First();
        }

        /// <summary>O trecho defasado para um lado, avaliado pelas regras (guardado pelo que a 1ª tem em volta dele); null se não fecha.</summary>
        private ResultadoDaModulacao? Resultado(SegmentoPosicionado posicionado, IReadOnlyList<PecaDaPrimeira> primeira, double deslocamento,
                                                bool acertarBatentes)
        {
            var margem = Math.Abs(deslocamento) + posicionado.Segmento.Linha.ModuloCm * 2;
            var emVolta = primeira
                .Where(peca => peca.FimNaLinhaCm > posicionado.InicioNaLinhaCm - margem && peca.InicioNaLinhaCm < posicionado.FimNaLinhaCm + margem)
                .ToList();

            var chave = $"{CacheDeModulacao.ChaveDo(posicionado.Segmento)}|{posicionado.InicioNaLinhaCm:F2}|{deslocamento:F2}|{acertarBatentes}|" +
                        string.Join(",", emVolta.Select(peca => $"{peca.Peca.ComprimentoCm}@{peca.InicioNaLinhaCm:F2}"));
            if (cache.TrechosDaSegundaDefasada.TryGetValue(chave, out var guardado))
                return guardado;

            if (!preenchedores.TryGetValue(posicionado.Segmento, out var preenchedor))
                preenchedores[posicionado.Segmento] = preenchedor = new PreenchedorDeZonas(posicionado.Segmento, configuracao, acertarBatentes: true, cache);

            var candidato = GeradorDaSegundaDefasada.Gerar(posicionado, emVolta, deslocamento, configuracao, preenchedor, acertarBatentes);

            // Null quando as zonas não fecham: a outra variante (ou o "modulado do zero") decide em MelhorVariante.
            var avaliado = candidato != null ? AvaliadorDeModulacao.Avaliar(posicionado.Segmento, configuracao, new[] { candidato }) : null;
            var resultado = avaliado?.Escolhido != null ? avaliado : null;

            cache.TrechosDaSegundaDefasada[chave] = resultado;
            return resultado;
        }
    }
}
