using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Linhas;

namespace JFSForge.Core.PrimeiraFiada.Modulacao
{
    /// <summary>
    /// Monta as formas possíveis de preencher um segmento (D10, etapa 1). Não tem opinião sobre qual é a melhor:
    /// quem decide são as regras. O gerador só garante que as medidas fecham dentro do que a configuração permite.
    /// </summary>
    /// <remarks>
    /// Para cada combinação de peças especiais (não inteiras), completa com o máximo de inteiros que cabe e trata a sobra
    /// conforme <see cref="OpcoesForaDoModulo"/>. Depois distribui as especiais entre o grupo do início, o grupo do fim e,
    /// no máximo uma, o miolo — e varia a ordem dentro de cada grupo.
    /// </remarks>
    public static class GeradorDeCandidatos
    {
        /// <summary>Limite de candidatos por segmento, para não travar com combinações absurdas.</summary>
        public const int MaximoDeCandidatos = 20000;

        /// <summary>Tamanho máximo de grupo para variar a ordem; acima disso usa uma ordem padrão.</summary>
        private const int MaximoDePecasParaVariarAOrdem = 4;

        // Limites de peças especiais por trecho e no meio: ficam na linha (LinhaDeBlocos.Limites), junto da tabela de peças.
        // As peças que fazem a quina não contam no limite: uma parede curta com quina nas duas pontas pode precisar de
        // 34 + 19 + 9 + 4 + 34 (teste no Revit: parede de 90 cm entre um T e um L).

        public sealed class Resultado
        {
            public IReadOnlyList<Candidato> Candidatos { get; }

            /// <summary>True se o limite de candidatos foi atingido (a lista está incompleta).</summary>
            public bool Truncado { get; }

            public Resultado(IReadOnlyList<Candidato> candidatos, bool truncado)
            {
                Candidatos = candidatos;
                Truncado = truncado;
            }
        }

        /// <param name="acertarBatentes">Soma os candidatos do gerador das aberturas (falso dentro das zonas dele).</param>
        public static Resultado Gerar(SegmentoDeModulacao segmento, ConfiguracaoPrimeiraFiada configuracao, bool acertarBatentes = true)
        {
            var resultado = GerarPeloTrechoInteiro(segmento, configuracao);
            if (!segmento.TemVaos || !acertarBatentes)
                return resultado;

            // Aberturas (D17): mais os candidatos que acertam os batentes; as regras escolhem.
            var comVaos = GeradorComVaos.Gerar(segmento, configuracao);
            return comVaos.Count == 0 ? resultado : new Resultado(resultado.Candidatos.Concat(comVaos).ToList(), resultado.Truncado);
        }

        /// <summary>Preenche o trecho inteiro, sem olhar os vãos (especiais nas pontas e no meio).</summary>
        private static Resultado GerarPeloTrechoInteiro(SegmentoDeModulacao segmento, ConfiguracaoPrimeiraFiada configuracao)
        {
            var linha = segmento.Linha;
            var comprimentoDoSegmento = segmento.ComprimentoCm;

            if (comprimentoDoSegmento <= configuracao.Tolerancias.FechamentoCm)
                return new Resultado(new[] { new Candidato(segmento, Array.Empty<PecaDaLinha>()) }, false);

            var blocoInteiro = linha.Principal(PapelPeca.Inteiro)!;
            var pecasEspeciais = linha.PecasNoTrecho(segmento.AlgumaPontaLivre).Where(peca => !peca.Cumpre(PapelPeca.Inteiro)).ToList();
            var limitePorPeca = pecasEspeciais.Select(peca => linha.CustoDasPecas.Da(peca.ComprimentoCm).MaximoPorTrecho).ToArray();
            var passoDoInteiro = blocoInteiro.ComprimentoCm + linha.JuntaCm;

            var candidatos = new List<Candidato>();
            var sequenciasJaGeradas = new HashSet<string>();

            var podeSerQuina = pecasEspeciais.Select(linha.CustoDasPecas.PodeSerQuina).ToArray();
            var pontasDeCanto = (segmento.PontaInicio == TipoDePonta.Canto ? 1 : 0) + (segmento.PontaFim == TipoDePonta.Canto ? 1 : 0);

            foreach (var quantidadePorPeca in TodasAsQuantidades(limitePorPeca))
            {
                // Peças de canto que ocupam uma ponta de canto não entram na conta; as demais (canto usado como enchimento) entram.
                var pecasDeQuina = quantidadePorPeca.Where((_, indice) => podeSerQuina[indice]).Sum();
                var especiaisQueContam = quantidadePorPeca.Sum() - Math.Min(pecasDeQuina, pontasDeCanto);
                if (especiaisQueContam > linha.Limites.EspeciaisPorTrecho)
                    continue;

                var especiaisUsadas = new List<PecaDaLinha>();
                for (var indice = 0; indice < pecasEspeciais.Count; indice++)
                    especiaisUsadas.AddRange(Enumerable.Repeat(pecasEspeciais[indice], quantidadePorPeca[indice]));

                var quantidadeDeEspeciais = especiaisUsadas.Count;
                var somaDasEspeciais = especiaisUsadas.Sum(peca => peca.ComprimentoCm);

                // Comprimento total com n inteiros = somaDasEspeciais + n·inteiro + (especiais + n − 1)·junta.
                // O maior n que cabe deixa sobra (juntas maiores); n + 1 passa um pouco do comprimento (juntas menores).
                var maiorQuantidadeQueCabe = (int)Math.Floor(
                    (comprimentoDoSegmento - somaDasEspeciais - (quantidadeDeEspeciais - 1) * linha.JuntaCm) / passoDoInteiro + 1e-9);

                foreach (var quantidadeDeInteiros in new[] { maiorQuantidadeQueCabe, maiorQuantidadeQueCabe + 1 })
                {
                    if (quantidadeDeInteiros < 0 || quantidadeDeEspeciais + quantidadeDeInteiros == 0)
                        continue;

                    var quantidadeDePecas = quantidadeDeEspeciais + quantidadeDeInteiros;
                    var comprimentoOcupado = somaDasEspeciais + quantidadeDeInteiros * blocoInteiro.ComprimentoCm + (quantidadeDePecas - 1) * linha.JuntaCm;
                    var sobra = comprimentoDoSegmento - comprimentoOcupado;

                    foreach (var tratamento in FormasDeTratarASobra(sobra, quantidadeDePecas, segmento, configuracao))
                    foreach (var sequencia in Arranjos(especiaisUsadas, blocoInteiro, quantidadeDeInteiros, linha.Limites.EspeciaisNoMeio))
                    {
                        var chave = $"{string.Join(",", sequencia.Select(peca => peca.ComprimentoCm))}|{tratamento.folgaNoInicio:0.###}|{tratamento.folgaNoFim:0.###}|{tratamento.acrescimoPorJunta:0.###}";
                        if (!sequenciasJaGeradas.Add(chave))
                            continue;

                        candidatos.Add(new Candidato(segmento, sequencia, tratamento.folgaNoInicio, tratamento.folgaNoFim, tratamento.acrescimoPorJunta,
                                                     tratamento.juntaDoInicioVaria, tratamento.juntaDoFimVaria));

                        if (candidatos.Count >= MaximoDeCandidatos)
                            return new Resultado(candidatos, truncado: true);
                    }
                }
            }

            return new Resultado(candidatos, truncado: false);
        }

        /// <summary>Todas as combinações de quantidades (de 0 até o limite) para cada posição do vetor de limites.</summary>
        private static IEnumerable<int[]> TodasAsQuantidades(int[] limites)
        {
            var atual = new int[limites.Length];

            while (true)
            {
                yield return (int[])atual.Clone();

                // Incrementa como um contador: zera as posições que chegaram ao limite e sobe a próxima.
                var posicao = 0;
                while (posicao < limites.Length && atual[posicao] == limites[posicao])
                {
                    atual[posicao] = 0;
                    posicao++;
                }

                if (posicao == limites.Length)
                    yield break;

                atual[posicao]++;
            }
        }

        private readonly record struct TratamentoDaSobra(
            double folgaNoInicio, double folgaNoFim, double acrescimoPorJunta, bool juntaDoInicioVaria, bool juntaDoFimVaria);

        /// <summary>
        /// Como fechar a sobra (positiva: falta peça; negativa: as peças passam um pouco do comprimento).
        /// Sobra zero → fecha exato. Senão, conforme <see cref="OpcoesForaDoModulo.Comportamento"/>.
        /// </summary>
        private static IEnumerable<TratamentoDaSobra> FormasDeTratarASobra(
            double sobra, int quantidadeDePecas, SegmentoDeModulacao segmento, ConfiguracaoPrimeiraFiada configuracao)
        {
            if (Math.Abs(sobra) <= configuracao.Tolerancias.FechamentoCm)
            {
                yield return new TratamentoDaSobra(0, 0, 0, false, false);
                yield break;
            }

            var opcoes = configuracao.ForaDoModulo;

            switch (opcoes.Comportamento)
            {
                case ComportamentoForaDoModulo.FolgaNaPontaLivre:
                    if (sobra > 0 && sobra <= opcoes.FolgaMaximaCm)
                    {
                        if (segmento.PontaInicio == TipoDePonta.Livre) yield return new TratamentoDaSobra(sobra, 0, 0, false, false);
                        if (segmento.PontaFim == TipoDePonta.Livre) yield return new TratamentoDaSobra(0, sobra, 0, false, false);
                    }
                    break;

                case ComportamentoForaDoModulo.DistribuirNasJuntas:
                    // Só a sobra que nenhuma combinação de peças fecha: menos que o menor passo (menor peça + junta; 5 cm na
                    // linha 14). Assim as juntas nunca fazem o papel de um 4 ou de um 9.
                    var linha = segmento.Linha;
                    var menorPasso = linha.MenorComprimentoNoTrecho(segmento.AlgumaPontaLivre) + linha.JuntaCm;
                    if (Math.Abs(sobra) >= menorPasso - configuracao.Tolerancias.FechamentoCm)
                        break;

                    // Variam as juntas entre peças e as das pontas que encostam num encontro ou num 54.
                    var juntaDoInicioVaria = segmento.PontaInicio is TipoDePonta.Encontro or TipoDePonta.PecaFixa;
                    var juntaDoFimVaria = segmento.PontaFim is TipoDePonta.Encontro or TipoDePonta.PecaFixa;
                    var quantidadeDeJuntas = quantidadeDePecas - 1 + (juntaDoInicioVaria ? 1 : 0) + (juntaDoFimVaria ? 1 : 0);
                    if (quantidadeDeJuntas <= 0)
                        break;

                    var acrescimoPorJunta = sobra / quantidadeDeJuntas;
                    if (opcoes.JuntaAceita(linha.JuntaCm + acrescimoPorJunta))
                        yield return new TratamentoDaSobra(0, 0, acrescimoPorJunta, juntaDoInicioVaria, juntaDoFimVaria);
                    break;

                case ComportamentoForaDoModulo.NaoLancar:
                    break;
            }
        }

        /// <summary>
        /// Distribui as especiais entre início, fim e miolo (até <paramref name="especiaisNoMeio"/>, centradas no trecho e
        /// separadas por um inteiro); varia a ordem dentro dos grupos.
        /// </summary>
        private static IEnumerable<List<PecaDaLinha>> Arranjos(List<PecaDaLinha> especiais, PecaDaLinha blocoInteiro, int quantidadeDeInteiros, int especiaisNoMeio)
        {
            var especiaisPorTipo = especiais
                .GroupBy(peca => peca.ComprimentoCm)
                .Select(grupo => (peca: grupo.First(), quantidade: grupo.Count()))
                .ToList();

            foreach (var pecasNoMiolo in OpcoesDeMiolo(especiaisPorTipo, quantidadeDeInteiros, especiaisNoMeio))
            {
                var restantesPorTipo = new List<(PecaDaLinha peca, int quantidade)>();
                foreach (var tipo in especiaisPorTipo)
                {
                    var usadasNoMiolo = pecasNoMiolo.Count(peca => peca.ComprimentoCm == tipo.peca.ComprimentoCm);
                    var quantidade = tipo.quantidade - usadasNoMiolo;
                    if (quantidade > 0) restantesPorTipo.Add((tipo.peca, quantidade));
                }

                foreach (var quantidadeNoInicioPorTipo in TodasAsQuantidades(restantesPorTipo.Select(tipo => tipo.quantidade).ToArray()))
                {
                    var grupoDoInicio = new List<PecaDaLinha>();
                    var grupoDoFim = new List<PecaDaLinha>();

                    for (var indice = 0; indice < restantesPorTipo.Count; indice++)
                    {
                        var (peca, quantidade) = restantesPorTipo[indice];
                        grupoDoInicio.AddRange(Enumerable.Repeat(peca, quantidadeNoInicioPorTipo[indice]));
                        grupoDoFim.AddRange(Enumerable.Repeat(peca, quantidade - quantidadeNoInicioPorTipo[indice]));
                    }

                    foreach (var ordemDoInicio in OrdensDoGrupo(grupoDoInicio, grupoDoInicio: true))
                    foreach (var ordemDoFim in OrdensDoGrupo(grupoDoFim, grupoDoInicio: false))
                    {
                        var sequencia = new List<PecaDaLinha>(ordemDoInicio);

                        if (pecasNoMiolo.Count == 0)
                        {
                            sequencia.AddRange(Enumerable.Repeat(blocoInteiro, quantidadeDeInteiros));
                        }
                        else
                        {
                            // Um inteiro entre cada peça do miolo; os demais divididos dos dois lados.
                            var inteirosDosLados = quantidadeDeInteiros - (pecasNoMiolo.Count - 1);
                            var inteirosAntesDoMiolo = inteirosDosLados / 2;

                            sequencia.AddRange(Enumerable.Repeat(blocoInteiro, inteirosAntesDoMiolo));
                            for (var indice = 0; indice < pecasNoMiolo.Count; indice++)
                            {
                                if (indice > 0)
                                    sequencia.Add(blocoInteiro);
                                sequencia.Add(pecasNoMiolo[indice]);
                            }
                            sequencia.AddRange(Enumerable.Repeat(blocoInteiro, inteirosDosLados - inteirosAntesDoMiolo));
                        }

                        sequencia.AddRange(ordemDoFim);
                        yield return sequencia;
                    }
                }
            }
        }

        /// <summary>
        /// Opções de peças no miolo: nenhuma, uma de cada tipo, ou duas (em cada ordem). Precisa de pelo menos um inteiro de
        /// cada lado e um entre elas.
        /// </summary>
        private static IEnumerable<List<PecaDaLinha>> OpcoesDeMiolo(List<(PecaDaLinha peca, int quantidade)> especiaisPorTipo, int quantidadeDeInteiros, int especiaisNoMeio)
        {
            yield return new List<PecaDaLinha>();

            if (quantidadeDeInteiros < 2 || especiaisNoMeio < 1)
                yield break;

            foreach (var tipo in especiaisPorTipo)
                yield return new List<PecaDaLinha> { tipo.peca };

            if (especiaisNoMeio < 2 || quantidadeDeInteiros < 3)
                yield break;

            foreach (var primeiro in especiaisPorTipo)
            foreach (var segundo in especiaisPorTipo)
            {
                var mesmoTipo = primeiro.peca.ComprimentoCm == segundo.peca.ComprimentoCm;
                if (mesmoTipo && primeiro.quantidade < 2)
                    continue;

                yield return new List<PecaDaLinha> { primeiro.peca, segundo.peca };
            }
        }

        /// <summary>
        /// Ordens distintas do grupo. Grupos grandes recebem uma ordem padrão:
        /// no início, canto primeiro e depois do menor para o maior; no fim, o espelho disso.
        /// </summary>
        private static IEnumerable<List<PecaDaLinha>> OrdensDoGrupo(List<PecaDaLinha> grupo, bool grupoDoInicio)
        {
            if (grupo.Count <= 1 || grupo.Count > MaximoDePecasParaVariarAOrdem)
            {
                var ordemPadrao = grupo
                    .OrderByDescending(peca => peca.Cumpre(PapelPeca.Canto))
                    .ThenBy(peca => peca.ComprimentoCm)
                    .ToList();

                if (!grupoDoInicio)
                    ordemPadrao.Reverse();

                yield return ordemPadrao;
                yield break;
            }

            foreach (var permutacao in PermutacoesDistintas(grupo))
                yield return permutacao;
        }

        private static IEnumerable<List<PecaDaLinha>> PermutacoesDistintas(List<PecaDaLinha> pecas)
        {
            if (pecas.Count <= 1)
            {
                yield return new List<PecaDaLinha>(pecas);
                yield break;
            }

            foreach (var primeiraPeca in pecas.GroupBy(peca => peca.ComprimentoCm).Select(grupo => grupo.First()))
            {
                var demais = new List<PecaDaLinha>(pecas);
                demais.Remove(primeiraPeca);

                foreach (var permutacaoDasDemais in PermutacoesDistintas(demais))
                {
                    permutacaoDasDemais.Insert(0, primeiraPeca);
                    yield return permutacaoDasDemais;
                }
            }
        }
    }
}
