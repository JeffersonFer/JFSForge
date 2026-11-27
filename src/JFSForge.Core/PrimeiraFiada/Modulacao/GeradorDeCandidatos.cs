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
        private const int MaximoParaPermutar = 4;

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
            var comprimento = segmento.ComprimentoCm;
            var fechamento = configuracao.Tolerancias.FechamentoCm;

            if (comprimento <= fechamento)
                return new Resultado(new[] { new Candidato(segmento, Array.Empty<PecaDaLinha>()) }, false);

            var inteiro = linha.Principal(PapelPeca.Inteiro)!;
            var especiais = linha.Pecas.Where(p => !p.Cumpre(PapelPeca.Inteiro)).ToList();
            var limites = especiais.Select(LimiteDe).ToArray();

            var candidatos = new List<Candidato>();
            var vistos = new HashSet<string>();
            var truncado = false;

            foreach (var contagem in Contagens(limites))
            {
                var multiset = new List<PecaDaLinha>();
                for (var i = 0; i < especiais.Count; i++)
                    multiset.AddRange(Enumerable.Repeat(especiais[i], contagem[i]));

                var nEsp = multiset.Count;
                var somaEsp = multiset.Sum(p => p.ComprimentoCm);
                var passo = inteiro.ComprimentoCm + linha.JuntaCm;

                // total(n) = somaEsp + n·I + (nEsp + n − 1)·J
                var nInteiros = (int)Math.Floor((comprimento - somaEsp - (nEsp - 1) * linha.JuntaCm) / passo + 1e-9);
                if (nInteiros < 0 || nEsp + nInteiros == 0)
                    continue;

                var k = nEsp + nInteiros;
                var total = somaEsp + nInteiros * inteiro.ComprimentoCm + (k - 1) * linha.JuntaCm;
                var sobra = comprimento - total;

                foreach (var (folgaIni, folgaFim, acrescimo) in TratamentosDaSobra(sobra, k, segmento, configuracao))
                foreach (var sequencia in Arranjos(multiset, inteiro, nInteiros))
                {
                    var chave = $"{string.Join(",", sequencia.Select(p => p.ComprimentoCm))}|{folgaIni:0.###}|{folgaFim:0.###}|{acrescimo:0.###}";
                    if (!vistos.Add(chave))
                        continue;

                    candidatos.Add(new Candidato(segmento, sequencia, folgaIni, folgaFim, acrescimo));

                    if (candidatos.Count >= MaximoDeCandidatos)
                    {
                        truncado = true;
                        return new Resultado(candidatos, truncado);
                    }
                }
            }

            return new Resultado(candidatos, truncado);
        }

        private static int LimiteDe(PecaDaLinha peca)
        {
            if (peca.Cumpre(PapelPeca.T)) return 1;
            return 2; // canto, meio e compensadores: até dois de cada
        }

        /// <summary>Todas as combinações de quantidades (0..limite) para cada peça especial.</summary>
        private static IEnumerable<int[]> Contagens(int[] limites)
        {
            var atual = new int[limites.Length];

            while (true)
            {
                yield return (int[])atual.Clone();

                var i = 0;
                while (i < limites.Length && atual[i] == limites[i])
                {
                    atual[i] = 0;
                    i++;
                }

                if (i == limites.Length)
                    yield break;

                atual[i]++;
            }
        }

        private static IEnumerable<(double folgaIni, double folgaFim, double acrescimo)> TratamentosDaSobra(
            double sobra, int quantidade, SegmentoDeModulacao segmento, ConfiguracaoPrimeiraFiada configuracao)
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
                    if (quantidade > 1 && sobra / (quantidade - 1) <= opcoes.AcrescimoMaximoPorJuntaCm)
                        yield return (0, 0, sobra / (quantidade - 1));
                    break;

                case ComportamentoForaDoModulo.NaoLancar:
                    break;
            }
        }

        /// <summary>
        /// Distribui as especiais entre início, fim e (no máximo uma) miolo; varia a ordem dentro dos grupos.
        /// </summary>
        private static IEnumerable<List<PecaDaLinha>> Arranjos(List<PecaDaLinha> especiais, PecaDaLinha inteiro, int nInteiros)
        {
            var tipos = especiais.GroupBy(p => p.ComprimentoCm).Select(g => (peca: g.First(), qtd: g.Count())).ToList();

            // Opções de miolo: nenhuma, ou uma peça de cada tipo (só faz sentido com inteiros dos dois lados).
            var opcoesDeMiolo = new List<PecaDaLinha?> { null };
            if (nInteiros >= 2)
                opcoesDeMiolo.AddRange(tipos.Select(t => (PecaDaLinha?)t.peca));

            foreach (var miolo in opcoesDeMiolo)
            {
                var restantes = new List<(PecaDaLinha peca, int qtd)>();
                foreach (var t in tipos)
                {
                    var qtd = t.qtd - (miolo != null && miolo.ComprimentoCm == t.peca.ComprimentoCm ? 1 : 0);
                    if (qtd > 0) restantes.Add((t.peca, qtd));
                }

                foreach (var noInicio in Divisoes(restantes))
                {
                    var grupoInicio = new List<PecaDaLinha>();
                    var grupoFim = new List<PecaDaLinha>();

                    for (var i = 0; i < restantes.Count; i++)
                    {
                        grupoInicio.AddRange(Enumerable.Repeat(restantes[i].peca, noInicio[i]));
                        grupoFim.AddRange(Enumerable.Repeat(restantes[i].peca, restantes[i].qtd - noInicio[i]));
                    }

                    foreach (var ordemInicio in Ordens(grupoInicio, inicio: true))
                    foreach (var ordemFim in Ordens(grupoFim, inicio: false))
                    {
                        var sequencia = new List<PecaDaLinha>(ordemInicio);
                        var metade = nInteiros / 2;

                        sequencia.AddRange(Enumerable.Repeat(inteiro, miolo == null ? nInteiros : metade));
                        if (miolo != null)
                        {
                            sequencia.Add(miolo);
                            sequencia.AddRange(Enumerable.Repeat(inteiro, nInteiros - metade));
                        }

                        sequencia.AddRange(ordemFim);
                        yield return sequencia;
                    }
                }
            }
        }

        /// <summary>Quantas peças de cada tipo vão para o grupo do início (o resto vai para o fim).</summary>
        private static IEnumerable<int[]> Divisoes(List<(PecaDaLinha peca, int qtd)> tipos)
            => Contagens(tipos.Select(t => t.qtd).ToArray());

        /// <summary>
        /// Ordens distintas do grupo. Grupos grandes recebem uma ordem padrão:
        /// no início, canto primeiro e depois do menor para o maior; no fim, o espelho disso.
        /// </summary>
        private static IEnumerable<List<PecaDaLinha>> Ordens(List<PecaDaLinha> grupo, bool inicio)
        {
            if (grupo.Count <= 1 || grupo.Count > MaximoParaPermutar)
            {
                var padrao = grupo
                    .OrderByDescending(p => p.Cumpre(PapelPeca.Canto))
                    .ThenBy(p => p.ComprimentoCm)
                    .ToList();

                if (!inicio)
                    padrao.Reverse();

                yield return padrao;
                yield break;
            }

            foreach (var permutacao in PermutacoesDistintas(grupo))
                yield return permutacao;
        }

        private static IEnumerable<List<PecaDaLinha>> PermutacoesDistintas(List<PecaDaLinha> itens)
        {
            if (itens.Count <= 1)
            {
                yield return new List<PecaDaLinha>(itens);
                yield break;
            }

            foreach (var primeiro in itens.GroupBy(p => p.ComprimentoCm).Select(g => g.First()))
            {
                var resto = new List<PecaDaLinha>(itens);
                resto.Remove(primeiro);

                foreach (var cauda in PermutacoesDistintas(resto))
                {
                    cauda.Insert(0, primeiro);
                    yield return cauda;
                }
            }
        }
    }
}
