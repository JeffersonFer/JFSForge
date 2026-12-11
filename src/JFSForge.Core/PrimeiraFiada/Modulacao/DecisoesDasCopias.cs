using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Geometria;
using JFSForge.Core.PrimeiraFiada.Nos;
using JFSForge.Core.PrimeiraFiada.Regras.QuemPassa;

namespace JFSForge.Core.PrimeiraFiada.Modulacao
{
    /// <summary>
    /// Uma parede de grupo que ficou de fora do cálculo porque outra do mesmo grupo (o representante) foi calculada; ela vai
    /// receber a cópia dos blocos dele. <paramref name="Invertida"/> = o eixo dela corre no sentido contrário ao do
    /// representante (a posição u nele vira L − u nela), como na replicação.
    /// </summary>
    public sealed record CopiaDeGrupo(string CopiaId, string RepresentanteId, bool Invertida);

    /// <summary>
    /// Cadeia pelos grupos (10/12, regra do usuário): um grupo por vez, na ordem em que chegam. Para cada grupo, olha os
    /// nós de TODAS as paredes dele (representante e cópias, levados à posição no representante): se a parede do outro lado
    /// já está modulada — blocos fixos no modelo ou um grupo já resolvido antes neste lançamento —, o grupo respeita essa
    /// modulação. O que sobra livre fica com as regras e a otimização (1º cálculo). A decisão vale para o grupo inteiro e
    /// o grupo passa a contar como modulado para os próximos. Duas paredes do grupo pedindo o oposto em nós gêmeos não
    /// tem solução: vale o primeiro e sai um aviso.
    /// </summary>
    public static class DecisoesDasCopias
    {
        /// <summary>Distância máxima entre o nó da cópia e o ponto correspondente no representante.</summary>
        public const double ToleranciaDePosicaoCm = 5;

        /// <param name="eixos">Processadas e vizinhas, com as cópias entre as vizinhas.</param>
        /// <param name="decisoesPorBlocos">Nós fixos por blocos de paredes que não vão ser refeitas (os blocos antigos das cópias não contam).</param>
        public static PlanoDaPrimeiraFiada Planejar(
            IReadOnlyCollection<EixoDeParede> eixos, ConfiguracaoPrimeiraFiada configuracao, IReadOnlySet<string> paredesProcessadas,
            IReadOnlyList<CopiaDeGrupo> copias, Func<No, IReadOnlySet<string>?>? decisoesPorBlocos = null)
        {
            var primeiro = PlanejadorComPrevisao.Planejar(eixos, configuracao, paredesProcessadas, decisoesPorBlocos);
            var paredes = eixos.ToDictionary(eixo => eixo.Id);
            var presentes = copias.Where(copia => paredes.ContainsKey(copia.CopiaId) && paredes.ContainsKey(copia.RepresentanteId)
                                               && paredesProcessadas.Contains(copia.RepresentanteId)).ToList();
            if (presentes.Count == 0)
                return primeiro;

            var avisos = new List<string>();
            var decididos = Decisoes(primeiro, paredes, presentes, configuracao, decisoesPorBlocos, avisos);
            if (decididos.Count == 0)
                return primeiro;

            IReadOnlySet<string>? Fixa(No no)
                => decididos.TryGetValue(Chave(no.Posicao), out var decisao) ? decisao : decisoesPorBlocos?.Invoke(no);

            var segundo = PlanejadorComPrevisao.Planejar(eixos, configuracao, paredesProcessadas, Fixa);
            if (avisos.Count == 0)
                return segundo;
            return new PlanoDaPrimeiraFiada(segundo.Grafo, segundo.Linhas, segundo.QuemPassa, segundo.Desvios,
                segundo.Avisos.Concat(avisos).ToList(), segundo.CustoTotal, segundo.CustoPelaRegra, segundo.CombinacoesAvaliadas, segundo.Tempo);
        }

        /// <summary>Decisões fixas por posição do nó, grupo a grupo (ver o resumo da classe).</summary>
        public static Dictionary<(long, long), IReadOnlySet<string>> Decisoes(
            PlanoDaPrimeiraFiada primeiro, IReadOnlyDictionary<string, EixoDeParede> paredes, IReadOnlyList<CopiaDeGrupo> copias,
            ConfiguracaoPrimeiraFiada configuracao, Func<No, IReadOnlySet<string>?>? decisoesPorBlocos = null, List<string>? avisos = null)
        {
            var decididos = new Dictionary<(long, long), IReadOnlySet<string>>();
            var nos = primeiro.Grafo.Nos.Where(no => no.Paredes.Count() > 1).ToList();

            IReadOnlySet<string>? Decisao(No no, string paredeId, bool passa)
            {
                var pelaRegra = DecisaoDeQuemPassa.PorRegra(no, paredes, configuracao.QuemPassa);
                if (pelaRegra.Count == 0)
                    return null;
                if (pelaRegra.Contains(paredeId) == passa)
                    return pelaRegra;
                var invertida = InversaoDeQuemPassa.NaSegundaFiada(no, pelaRegra);
                return invertida.Contains(paredeId) == passa ? invertida : null;
            }

            foreach (var grupo in copias.GroupBy(copia => copia.RepresentanteId))
            {
                var representanteId = grupo.Key;
                var eixoDoRepresentante = paredes[representanteId];
                var instancias = new List<(string paredeId, bool invertida)> { (representanteId, false) };
                instancias.AddRange(grupo.Select(copia => (copia.CopiaId, copia.Invertida)));

                // Cada nó de cada parede do grupo, com o nó correspondente no representante.
                var gemeos = new List<(No no, string paredeId, No noDoRepresentante)>();
                foreach (var (paredeId, invertida) in instancias)
                {
                    var eixo = paredes[paredeId];
                    foreach (var no in nos.Where(no => no.Paredes.Contains(paredeId)))
                    {
                        var posicao = eixo.PosicaoDe(no.Posicao);
                        var noRepresentante = invertida ? eixo.ComprimentoCm - posicao : posicao;
                        var correspondente = nos
                            .Where(outro => outro.Paredes.Contains(representanteId))
                            .Select(outro => (outro, distancia: Math.Abs(eixoDoRepresentante.PosicaoDe(outro.Posicao) - noRepresentante)))
                            .Where(item => item.distancia <= ToleranciaDePosicaoCm)
                            .OrderBy(item => item.distancia)
                            .Select(item => item.outro)
                            .FirstOrDefault();
                        if (correspondente != null)
                            gemeos.Add((no, paredeId, correspondente));
                    }
                }

                foreach (var noDoRepresentante in gemeos.Select(item => item.noDoRepresentante).Distinct())
                {
                    var destes = gemeos.Where(item => item.noDoRepresentante == noDoRepresentante).ToList();

                    // O que já está modulado do outro lado: grupo resolvido antes ou blocos fixos.
                    var exigencias = new List<(bool passa, string paredeId, No no)>();
                    foreach (var (no, paredeId, _) in destes)
                    {
                        var fixa = decididos.TryGetValue(Chave(no.Posicao), out var jaDecidida) ? jaDecidida : decisoesPorBlocos?.Invoke(no);
                        if (fixa != null)
                            exigencias.Add((fixa.Contains(paredeId), paredeId, no));
                    }

                    bool passa;
                    if (exigencias.Count > 0)
                    {
                        passa = exigencias[0].passa;
                        var contraria = exigencias.FirstOrDefault(item => item.passa != passa);
                        if (contraria.paredeId != null)
                            avisos?.Add($"Grupo de {paredes[representanteId].Nome}: {paredes[exigencias[0].paredeId].Nome} e " +
                                        $"{paredes[contraria.paredeId].Nome} encontram vizinhas já moduladas que pedem o contrário no mesmo nó " +
                                        "do grupo; valeu a primeira e o grupo vai divergir ali.");
                    }
                    else if (primeiro.QuemPassa.TryGetValue(noDoRepresentante.Id, out var livre))
                        passa = livre.Contains(representanteId);
                    else
                        continue;

                    foreach (var (no, paredeId, _) in destes)
                    {
                        var chave = Chave(no.Posicao);
                        if (decididos.ContainsKey(chave) || decisoesPorBlocos?.Invoke(no) != null)
                            continue; // já modulado (é de onde veio a exigência)
                        if (Decisao(no, paredeId, passa) is { } decisao)
                            decididos[chave] = decisao;
                    }
                }
            }

            return decididos;
        }

        private static (long, long) Chave(Vetor2 posicao) => ((long)Math.Round(posicao.X * 10), (long)Math.Round(posicao.Y * 10));
    }
}
