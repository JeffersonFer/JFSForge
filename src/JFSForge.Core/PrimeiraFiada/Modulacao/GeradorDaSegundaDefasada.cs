using JFSForge.Core.PrimeiraFiada.Aberturas;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Regras;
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
        /// <summary>Folga de medida ao comparar posições (a mesma do batente).</summary>
        private const double ToleranciaCm = MedicaoDeBatentes.ToleranciaCm;

        /// <summary>Quantas vezes tirar uma peça deslocada da ponta de uma zona que não fecha antes de desistir.</summary>
        private const int TentativasPorZona = 6;

        /// <param name="primeira">Peças da 1ª fiada da linha toda, na coordenada da linha.</param>
        /// <param name="deslocamentoCm">Defasagem com sinal: positiva desloca para o fim da linha, negativa para o início.</param>
        /// <returns>O candidato defasado do trecho, ou null se as zonas não fecharem.</returns>
        /// <param name="preenchedor">Preenchedor do trecho (guarda as zonas já preenchidas entre chamadas).</param>
        /// <param name="acertarBatentes">
        /// Tira as peças deslocadas em volta dos batentes que a defasagem quebrou, para a zona ser refeita acertando o batente.
        /// Falso = a 1ª deslocada atravessa os batentes (o compatibilizador corta depois): a escolha compara os dois e a
        /// defasagem vence quando o acerto do batente criaria junta a prumo com a 1ª.
        /// </param>
        public static Candidato? Gerar(SegmentoPosicionado posicionado, IReadOnlyList<PecaDaPrimeira> primeira, double deslocamentoCm,
                                       ConfiguracaoPrimeiraFiada configuracao, PreenchedorDeZonas preenchedor, bool acertarBatentes = true)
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
            if (acertarBatentes)
                TirarPecasDosBatentesQuebrados(fixas, segmento, configuracao);

            // 3. Zonas entre as peças que ficaram (e nas pontas), preenchidas de novo; zona que não fecha perde a peça vizinha.

            // 4. Uma restrição pode pegar a emenda entre uma peça deslocada e a zona refeita (ex.: dois compensadores vizinhos).
            //    Aí saem as peças deslocadas da borda das zonas — primeiro os compensadores, depois as outras — e refaz.
            var restricoes = RegistroDeRegras.Ativas(segmento.Linha, configuracao).Where(regra => regra.Regra.Tipo == TipoDeRegra.Restricao).ToList();
            var contexto = new ContextoDeAvaliacao(segmento, configuracao);

            // A 1ª deslocada original (antes de tirar peças da borda): usada para garantir a defasagem se nada fechar.
            var fixasOriginais = fixas.ToList();

            for (var rodada = 0; rodada < RodadasNaBorda; rodada++)
            {
                var candidato = Preencher(fixas, segmento, preenchedor, junta);
                if (candidato == null)
                    return MontarDefasagemGarantida(fixasOriginais, segmento);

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

            var ultima = Preencher(fixas, segmento, preenchedor, junta);
            if (ultima != null && !restricoes.Any(restricao => restricao.Regra.Avaliar(ultima, contexto).Elimina))
                return ultima;

            // Defasagem sempre (princípio do usuário): se nada fecha dentro do módulo, mantém a 1ª deslocada e joga a sobra
            // de cada ponta para a junta, junto dos nós (o trecho fica pintado), em vez de desistir e modular do zero.
            return MontarDefasagemGarantida(fixasOriginais, segmento) ?? ultima;
        }

        /// <summary>
        /// A 1ª deslocada com o ajuste todo nas pontas, junto dos nós: as peças deslocadas ficam onde estão e a sobra de
        /// cada ponta vira junta variável. Garante a defasagem quando nenhuma modulação fecha dentro do módulo.
        /// Null só quando não há peça deslocada (trecho menor que uma peça — não há o que defasar).
        /// </summary>
        private static Candidato? MontarDefasagemGarantida(IReadOnlyList<(double inicio, PecaDaLinha peca)> fixas, SegmentoDeModulacao segmento)
        {
            if (fixas.Count == 0)
                return null;

            static double Fim((double inicio, PecaDaLinha peca) peca) => peca.inicio + peca.peca.ComprimentoCm;

            var pecas = fixas.Select(peca => peca.peca).ToList();
            var juntas = new List<double>();
            for (var indice = 1; indice < fixas.Count; indice++)
                juntas.Add(fixas[indice].inicio - Fim(fixas[indice - 1]));

            var acrescimoInicio = Math.Max(0, fixas[0].inicio);
            var acrescimoFim = Math.Max(0, segmento.ComprimentoCm - Fim(fixas[^1]));

            return Candidato.ComJuntas(segmento, pecas, juntas, acrescimoInicio, acrescimoFim);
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
        /// Batentes que a defasagem quebrou (D17): medidos e julgados como na regra <see cref="PecaNoBatente"/>. Num batente
        /// fora da regra saem as peças deslocadas a até um módulo dele, para a zona ser refeita pelo gerador das aberturas.
        /// </summary>
        private static void TirarPecasDosBatentesQuebrados(List<(double inicio, PecaDaLinha peca)> fixas, SegmentoDeModulacao segmento,
                                                           ConfiguracaoPrimeiraFiada configuracao)
        {
            var linha = segmento.Linha;

            foreach (var vao in segmento.Vaos)
            foreach (var batente in MedicaoDeBatentes.BatentesDentroDoTrecho(vao, segmento.ComprimentoCm, linha.JuntaCm))
            {
                var extensoes = fixas.Select(peca => (peca.inicio, peca.inicio + peca.peca.ComprimentoCm)).ToList();
                var medida = MedicaoDeBatentes.Medir(extensoes, batente, segmento.ComprimentoCm, linha);
                var peca = medida.IndiceDaPeca is { } indice ? fixas[indice].peca : null;
                var (_, problema) = PecaNoBatente.AvaliarBatente(medida.Encontro, peca, medida.SobraForaCm, "batente", linha, configuracao, segmento.AlgumaPontaLivre);

                if (problema != null)
                    fixas.RemoveAll(fixa => fixa.inicio < batente.PosicaoCm + linha.ModuloCm
                                         && fixa.inicio + fixa.peca.ComprimentoCm > batente.PosicaoCm - linha.ModuloCm);
            }
        }
    }
}
