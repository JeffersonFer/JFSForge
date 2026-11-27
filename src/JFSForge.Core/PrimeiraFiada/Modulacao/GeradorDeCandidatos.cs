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

        /// <summary>
        /// Total máximo de peças especiais (não inteiras) num segmento, <b>sem contar as peças de canto que ocupam
        /// pontas de canto</b> do segmento. Mais especiais que isso não vencem e multiplicavam os candidatos.
        /// Esses cantos ficam de fora porque uma parede curta com canto nas duas pontas pode precisar de
        /// 34 + 19 + 9 + 4 + 34 (teste no Revit: parede de 90 cm entre um T e um L).
        /// </summary>
        public const int MaximoDePecasEspeciaisPorSegmento = 4;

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

        public static Resultado Gerar(SegmentoDeModulacao segmento, ConfiguracaoPrimeiraFiada configuracao)
        {
            var linha = segmento.Linha;
            var comprimentoDoSegmento = segmento.ComprimentoCm;

            if (comprimentoDoSegmento <= configuracao.Tolerancias.FechamentoCm)
                return new Resultado(new[] { new Candidato(segmento, Array.Empty<PecaDaLinha>()) }, false);

            var blocoInteiro = linha.Principal(PapelPeca.Inteiro)!;
            var pecasEspeciais = linha.Pecas.Where(peca => !peca.Cumpre(PapelPeca.Inteiro)).ToList();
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
                if (especiaisQueContam > MaximoDePecasEspeciaisPorSegmento)
                    continue;

                var especiaisUsadas = new List<PecaDaLinha>();
                for (var indice = 0; indice < pecasEspeciais.Count; indice++)
                    especiaisUsadas.AddRange(Enumerable.Repeat(pecasEspeciais[indice], quantidadePorPeca[indice]));

                var quantidadeDeEspeciais = especiaisUsadas.Count;
                var somaDasEspeciais = especiaisUsadas.Sum(peca => peca.ComprimentoCm);

                // Comprimento total com n inteiros = somaDasEspeciais + n·inteiro + (especiais + n − 1)·junta.
                var quantidadeDeInteiros = (int)Math.Floor(
                    (comprimentoDoSegmento - somaDasEspeciais - (quantidadeDeEspeciais - 1) * linha.JuntaCm) / passoDoInteiro + 1e-9);

                if (quantidadeDeInteiros < 0 || quantidadeDeEspeciais + quantidadeDeInteiros == 0)
                    continue;

                var quantidadeDePecas = quantidadeDeEspeciais + quantidadeDeInteiros;
                var comprimentoOcupado = somaDasEspeciais + quantidadeDeInteiros * blocoInteiro.ComprimentoCm + (quantidadeDePecas - 1) * linha.JuntaCm;
                var sobra = comprimentoDoSegmento - comprimentoOcupado;

                foreach (var (folgaNoInicio, folgaNoFim, acrescimoPorJunta) in FormasDeTratarASobra(sobra, quantidadeDePecas, segmento, configuracao))
                foreach (var sequencia in Arranjos(especiaisUsadas, blocoInteiro, quantidadeDeInteiros))
                {
                    var chave = $"{string.Join(",", sequencia.Select(peca => peca.ComprimentoCm))}|{folgaNoInicio:0.###}|{folgaNoFim:0.###}|{acrescimoPorJunta:0.###}";
                    if (!sequenciasJaGeradas.Add(chave))
                        continue;

                    candidatos.Add(new Candidato(segmento, sequencia, folgaNoInicio, folgaNoFim, acrescimoPorJunta));

                    if (candidatos.Count >= MaximoDeCandidatos)
                        return new Resultado(candidatos, truncado: true);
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

        private static IEnumerable<(double folgaNoInicio, double folgaNoFim, double acrescimoPorJunta)> FormasDeTratarASobra(
            double sobra, int quantidadeDePecas, SegmentoDeModulacao segmento, ConfiguracaoPrimeiraFiada configuracao)
        {
            if (sobra <= configuracao.Tolerancias.FechamentoCm)
            {
                yield return (0, 0, 0);
                yield break;
            }

            var opcoes = configuracao.ForaDoModulo;

            switch (opcoes.Comportamento)
            {
                case ComportamentoForaDoModulo.FolgaNaPontaLivre:
                    if (sobra <= opcoes.FolgaMaximaCm)
                    {
                        if (segmento.PontaInicio == TipoDePonta.Livre) yield return (sobra, 0, 0);
                        if (segmento.PontaFim == TipoDePonta.Livre) yield return (0, sobra, 0);
                    }
                    break;

                case ComportamentoForaDoModulo.DistribuirNasJuntas:
                    var quantidadeDeJuntas = quantidadeDePecas - 1;
                    if (quantidadeDeJuntas > 0 && sobra / quantidadeDeJuntas <= opcoes.AcrescimoMaximoPorJuntaCm)
                        yield return (0, 0, sobra / quantidadeDeJuntas);
                    break;

                case ComportamentoForaDoModulo.NaoLancar:
                    break;
            }
        }

        /// <summary>Até quantas peças especiais ficam no miolo do trecho (separadas por um inteiro entre elas).</summary>
        private const int MaximoDePecasNoMiolo = 2;

        /// <summary>
        /// Distribui as especiais entre início, fim e miolo (até <see cref="MaximoDePecasNoMiolo"/>, centradas no trecho e
        /// separadas por um inteiro); varia a ordem dentro dos grupos.
        /// </summary>
        private static IEnumerable<List<PecaDaLinha>> Arranjos(List<PecaDaLinha> especiais, PecaDaLinha blocoInteiro, int quantidadeDeInteiros)
        {
            var especiaisPorTipo = especiais
                .GroupBy(peca => peca.ComprimentoCm)
                .Select(grupo => (peca: grupo.First(), quantidade: grupo.Count()))
                .ToList();

            foreach (var pecasNoMiolo in OpcoesDeMiolo(especiaisPorTipo, quantidadeDeInteiros))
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
        private static IEnumerable<List<PecaDaLinha>> OpcoesDeMiolo(List<(PecaDaLinha peca, int quantidade)> especiaisPorTipo, int quantidadeDeInteiros)
        {
            yield return new List<PecaDaLinha>();

            if (quantidadeDeInteiros < 2)
                yield break;

            foreach (var tipo in especiaisPorTipo)
                yield return new List<PecaDaLinha> { tipo.peca };

            if (MaximoDePecasNoMiolo < 2 || quantidadeDeInteiros < 3)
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
