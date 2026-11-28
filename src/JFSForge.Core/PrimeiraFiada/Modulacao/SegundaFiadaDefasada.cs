using JFSForge.Core.PrimeiraFiada.Aberturas;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Regras;
using JFSForge.Core.PrimeiraFiada.Regras.Amarracao;
using JFSForge.Core.PrimeiraFiada.Regras.Preferencias;

namespace JFSForge.Core.PrimeiraFiada.Modulacao
{
    /// <summary>Uma peça da 1ª fiada na coordenada da linha (prevista ou lida dos blocos do modelo).</summary>
    public readonly record struct PecaDaPrimeira(double InicioNaLinhaCm, PecaDaLinha Peca)
    {
        public double FimNaLinhaCm => InicioNaLinhaCm + Peca.ComprimentoCm;
    }

    /// <summary>
    /// Monta um trecho da 2ª fiada como a 1ª deslocada (D18): as peças da 1ª, deslocadas pela defasagem, ficam onde cabem
    /// inteiras no trecho; as pontas junto dos nós e os batentes que a defasagem quebrou são preenchidos de novo pelo
    /// <see cref="PreenchedorDeZonas"/> (gerador e regras de sempre).
    /// </summary>
    public static class GeradorDaSegundaDefasada
    {
        /// <summary>Folga de medida ao comparar posições (arredondamentos).</summary>
        private const double ToleranciaCm = 0.1;

        /// <summary>Quantas vezes tirar uma peça deslocada da ponta de uma zona que não fecha antes de desistir.</summary>
        private const int TentativasPorZona = 6;

        /// <param name="primeira">Peças da 1ª fiada da linha toda, na coordenada da linha.</param>
        /// <param name="deslocamentoCm">Defasagem com sinal: positiva desloca para o fim da linha, negativa para o início.</param>
        /// <returns>O candidato defasado do trecho, ou null se as zonas não fecharem.</returns>
        /// <param name="preenchedor">Preenchedor do trecho (guarda as zonas já preenchidas entre chamadas).</param>
        public static Candidato? Gerar(SegmentoPosicionado posicionado, IReadOnlyList<PecaDaPrimeira> primeira, double deslocamentoCm,
                                       ConfiguracaoPrimeiraFiada configuracao, PreenchedorDeZonas preenchedor)
        {
            var segmento = posicionado.Segmento;
            var comprimento = segmento.ComprimentoCm;
            var junta = segmento.Linha.JuntaCm;

            // 1. As peças da 1ª deslocadas que cabem inteiras no trecho (coordenada do trecho).
            var fixas = primeira
                .Select(peca => (inicio: peca.InicioNaLinhaCm + deslocamentoCm - posicionado.InicioNaLinhaCm, peca: peca.Peca))
                .Where(peca => peca.inicio >= -ToleranciaCm && peca.inicio + peca.peca.ComprimentoCm <= comprimento + ToleranciaCm)
                .OrderBy(peca => peca.inicio)
                .ToList();

            // 2. Batentes que a defasagem quebrou: as peças em volta saem e a zona é refeita acertando o batente.
            TirarPecasDosBatentesQuebrados(fixas, segmento, configuracao);

            // 3. Zonas entre as peças que ficaram (e nas pontas), preenchidas de novo; zona que não fecha perde a peça vizinha.

            // 4. Uma restrição pode pegar a emenda entre uma peça deslocada e a zona refeita (ex.: dois compensadores vizinhos).
            //    Aí saem as peças deslocadas da borda das zonas — primeiro os compensadores, depois as outras — e refaz.
            var restricoes = RegistroDeRegras.Ativas(segmento.Linha, configuracao).Where(regra => regra.Regra.Tipo == TipoDeRegra.Restricao).ToList();
            var contexto = new ContextoDeAvaliacao(segmento, configuracao);

            for (var rodada = 0; rodada < RodadasNaBorda; rodada++)
            {
                var candidato = Preencher(fixas, segmento, preenchedor, junta);
                if (candidato == null)
                    return null;

                if (!restricoes.Any(restricao => restricao.Regra.Avaliar(candidato, contexto).Elimina))
                    return candidato;

                var daBorda = PecasDaBorda(fixas, segmento.ComprimentoCm, junta);
                var tirar = rodada == 0 ? daBorda.Where(indice => !fixas[indice].peca.Cumpre(PapelPeca.Inteiro)).ToList() : daBorda;
                if (tirar.Count == 0)
                    tirar = daBorda;
                if (tirar.Count == 0)
                    return candidato;

                foreach (var indice in tirar.OrderByDescending(indice => indice))
                    fixas.RemoveAt(indice);
            }

            return Preencher(fixas, segmento, preenchedor, junta);
        }

        /// <summary>Quantas vezes tirar as peças da borda das zonas quando uma restrição elimina o trecho.</summary>
        private const int RodadasNaBorda = 3;

        /// <summary>Monta o trecho; zona que não fecha perde a peça deslocada vizinha (até não sobrar o que tirar).</summary>
        private static Candidato? Preencher(List<(double inicio, PecaDaLinha peca)> fixas, SegmentoDeModulacao segmento,
                                            PreenchedorDeZonas preenchedor, double junta)
        {
            for (var tentativa = 0; tentativa <= TentativasPorZona * 2 + fixas.Count; tentativa++)
            {
                var itens = MontarItens(fixas, segmento, preenchedor, junta, out var pecaQueAtrapalha);
                if (itens != null)
                    return PreenchedorDeZonas.Montar(segmento, itens);

                if (pecaQueAtrapalha is not { } indice)
                    return null;

                fixas.RemoveAt(indice);
            }

            return null;
        }

        /// <summary>Peças deslocadas encostadas numa zona (a de antes ou a de depois não é outra peça deslocada a uma junta).</summary>
        private static List<int> PecasDaBorda(List<(double inicio, PecaDaLinha peca)> fixas, double comprimento, double junta)
        {
            bool Colada(int primeira, int segunda)
                => Math.Abs(fixas[segunda].inicio - (fixas[primeira].inicio + fixas[primeira].peca.ComprimentoCm) - junta) <= junta;

            var daBorda = new List<int>();
            for (var indice = 0; indice < fixas.Count; indice++)
            {
                var zonaAntes = indice == 0 ? fixas[0].inicio > ToleranciaCm : !Colada(indice - 1, indice);
                var zonaDepois = indice == fixas.Count - 1
                    ? fixas[indice].inicio + fixas[indice].peca.ComprimentoCm < comprimento - ToleranciaCm
                    : !Colada(indice, indice + 1);
                if (zonaAntes || zonaDepois)
                    daBorda.Add(indice);
            }

            return daBorda;
        }

        /// <summary>
        /// Zonas e peças em ordem. Null quando uma zona não fecha; <paramref name="pecaQueAtrapalha"/> diz qual peça fixa
        /// tirar para aumentar essa zona (null se não há o que tirar).
        /// </summary>
        private static List<ItemDoSegmento>? MontarItens(List<(double inicio, PecaDaLinha peca)> fixas, SegmentoDeModulacao segmento,
                                                         PreenchedorDeZonas preenchedor, double junta, out int? pecaQueAtrapalha)
        {
            var itens = new List<ItemDoSegmento>();
            var comprimento = segmento.ComprimentoCm;
            pecaQueAtrapalha = null;

            for (var indice = 0; indice <= fixas.Count; indice++)
            {
                var ehOInicio = indice == 0;
                var ehOFim = indice == fixas.Count;
                var inicioDaZona = ehOInicio ? 0 : fixas[indice - 1].inicio + fixas[indice - 1].peca.ComprimentoCm + junta;
                var fimDaZona = ehOFim ? comprimento : fixas[indice].inicio - junta;

                // Peça encostada na ponta do trecho (ou na peça anterior a uma junta): não há zona.
                var encostada = ehOInicio ? !ehOFim && fixas[0].inicio <= ToleranciaCm
                              : ehOFim ? fixas[^1].inicio + fixas[^1].peca.ComprimentoCm >= comprimento - ToleranciaCm
                              : fimDaZona - inicioDaZona <= -junta + ToleranciaCm && fimDaZona - inicioDaZona >= -junta - ToleranciaCm;

                if (encostada && !ehOInicio && !ehOFim)
                {
                    // A junta da 1ª entre as duas peças (pode ter vindo variável).
                    itens.Add(ItemDoSegmento.DeZona(ZonaPreenchida.SemPeca(fimDaZona - inicioDaZona + 2 * junta)));
                }
                else if (!encostada)
                {
                    var pontaInicio = ehOInicio ? PontaDaZona.DoInicioDo(segmento) : PontaDaZona.JuntoDeUmaPeca(juntaAjustavel: true);
                    var pontaFim = ehOFim ? PontaDaZona.DoFimDo(segmento) : PontaDaZona.JuntoDeUmaPeca(juntaAjustavel: true);
                    var comVaos = segmento.Vaos.Any(vao => vao.FimCm > inicioDaZona && vao.InicioCm < fimDaZona);
                    var zona = preenchedor.Preencher(inicioDaZona, fimDaZona, pontaInicio, pontaFim, comVaos, quantas: 1).FirstOrDefault();

                    if (zona == null)
                    {
                        if (fixas.Count == 0)
                            return null;
                        // Tira a peça fixa vizinha da zona (a de depois; na última zona, a de antes).
                        pecaQueAtrapalha = ehOFim ? fixas.Count - 1 : indice;
                        return null;
                    }

                    itens.Add(ItemDoSegmento.DeZona(zona));
                }

                if (!ehOFim)
                    itens.Add(ItemDoSegmento.DePeca(fixas[indice].peca));
            }

            return itens;
        }

        /// <summary>
        /// Para cada batente que vira âncora (D17), confere se a peça deslocada fica faceando (peça permitida faceando) ou
        /// atravessando com uma sobra boa (junta na faixa ideal). Senão tira as peças a até um módulo do batente, para a
        /// zona ser refeita pelo gerador das aberturas.
        /// </summary>
        private static void TirarPecasDosBatentesQuebrados(List<(double inicio, PecaDaLinha peca)> fixas, SegmentoDeModulacao segmento,
                                                           ConfiguracaoPrimeiraFiada configuracao)
        {
            var linha = segmento.Linha;
            var minimo = (linha.Principal(PapelPeca.Meio)?.ComprimentoCm ?? 0) + linha.JuntaCm;

            foreach (var vao in segmento.Vaos)
            {
                if (vao.InicioCm >= minimo && !BatenteBom(fixas, vao.InicioCm, foraAntes: true, linha, configuracao))
                    fixas.RemoveAll(peca => peca.inicio < vao.InicioCm + linha.ModuloCm && peca.inicio + peca.peca.ComprimentoCm > vao.InicioCm - linha.ModuloCm);

                if (segmento.ComprimentoCm - vao.FimCm >= minimo && !BatenteBom(fixas, vao.FimCm, foraAntes: false, linha, configuracao))
                    fixas.RemoveAll(peca => peca.inicio < vao.FimCm + linha.ModuloCm && peca.inicio + peca.peca.ComprimentoCm > vao.FimCm - linha.ModuloCm);
            }
        }

        private static bool BatenteBom(List<(double inicio, PecaDaLinha peca)> fixas, double batente, bool foraAntes, LinhaDeBlocos linha,
                                       ConfiguracaoPrimeiraFiada configuracao)
        {
            foreach (var (inicio, peca) in fixas)
            {
                var fim = inicio + peca.ComprimentoCm;
                var faceando = foraAntes ? Math.Abs(fim - batente) <= ToleranciaCm : Math.Abs(inicio - batente) <= ToleranciaCm;
                if (faceando)
                    return linha.CustoDasPecas.Da(peca).NoBatente != null;

                if (inicio < batente - ToleranciaCm && fim > batente + ToleranciaCm)
                {
                    var sobra = foraAntes ? batente - inicio : fim - batente;
                    return PecaNoBatente.PecaParaASobra(sobra, linha, configuracao) is { juntaNaFaixaIdeal: true };
                }
            }

            return false;
        }
    }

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

            var porLado = lados.ToDictionary(lado => lado, lado => segunda.Segmentos.Select(posicionado => Resultado(posicionado, primeira, lado * defasagem)).ToList());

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
                if (!posicionado.Segmento.Vaos.Any(vao => vao.CortaAFiada && centro >= vao.InicioCm - junta && centro <= vao.FimCm + junta))
                    juntas.Add(posicionado.InicioNaLinhaCm + centro);
            }

            return juntas;
        }

        /// <summary>O trecho defasado para um lado, avaliado pelas regras (guardado pelo que a 1ª tem em volta dele).</summary>
        private ResultadoDaModulacao Resultado(SegmentoPosicionado posicionado, IReadOnlyList<PecaDaPrimeira> primeira, double deslocamento)
        {
            var margem = Math.Abs(deslocamento) + posicionado.Segmento.Linha.ModuloCm * 2;
            var emVolta = primeira
                .Where(peca => peca.FimNaLinhaCm > posicionado.InicioNaLinhaCm - margem && peca.InicioNaLinhaCm < posicionado.FimNaLinhaCm + margem)
                .ToList();

            var chave = $"{CacheDeModulacao.ChaveDo(posicionado.Segmento)}|{posicionado.InicioNaLinhaCm:F2}|{deslocamento:F2}|" +
                        string.Join(",", emVolta.Select(peca => $"{peca.Peca.ComprimentoCm}@{peca.InicioNaLinhaCm:F2}"));
            if (cache.TrechosDaSegundaDefasada.TryGetValue(chave, out var guardado))
                return guardado;

            if (!preenchedores.TryGetValue(posicionado.Segmento, out var preenchedor))
                preenchedores[posicionado.Segmento] = preenchedor = new PreenchedorDeZonas(posicionado.Segmento, configuracao, acertarBatentes: true, cache);

            var candidato = GeradorDaSegundaDefasada.Gerar(posicionado, emVolta, deslocamento, configuracao, preenchedor);

            // Sempre defasada (D18); se as zonas não fecharem de jeito nenhum, o trecho é modulado do zero, com aviso.
            var resultado = candidato != null ? AvaliadorDeModulacao.Avaliar(posicionado.Segmento, configuracao, new[] { candidato }) : null;

            if (resultado?.Escolhido == null)
            {
                var alternativa = cache.Modular(posicionado.Segmento);
                resultado = new ResultadoDaModulacao(alternativa.Segmento, alternativa.Escolhido, alternativa.Melhores, alternativa.Gerados,
                                                     alternativa.Eliminados, alternativa.EliminacoesPorRegra,
                                                     alternativa.Avisos.Append($"{posicionado.Segmento.Descricao}: não foi possível defasar a 1ª; trecho modulado do zero.").ToList());
            }

            cache.TrechosDaSegundaDefasada[chave] = resultado;
            return resultado;
        }
    }
}
