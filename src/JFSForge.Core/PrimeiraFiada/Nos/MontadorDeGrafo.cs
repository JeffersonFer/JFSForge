using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Geometria;

namespace JFSForge.Core.PrimeiraFiada.Nos
{
    /// <summary>
    /// Monta o grafo de nós a partir dos eixos do núcleo das paredes (D8).
    /// </summary>
    /// <remarks>
    /// Passos:
    /// 1. Interseção de cada par de eixos não paralelos (retas infinitas), aceita se cair dentro das duas paredes
    ///    com uma folga de meia espessura da outra + <see cref="Tolerancias.PontaQuaseEncostadaCm"/>.
    ///    Isso cobre o pé de T que para na face da cabeça e paredes desenhadas um pouco além do eixo.
    /// 2. Interseção perto de uma ponta (dentro da mesma folga) conta como "a parede termina ali";
    ///    no meio, como "a parede atravessa".
    /// 3. Pontas que não encostaram em nada viram pontas livres.
    /// 4. Pontos a menos de <see cref="Tolerancias.AgrupamentoDeNosCm"/> uns dos outros formam um só nó.
    /// 5. Cada nó é classificado pelo número de braços e pelos ângulos (tolerância <see cref="Tolerancias.ParalelismoGraus"/>).
    /// 6. Os trechos de cada parede são os pedaços entre nós consecutivos ao longo do eixo.
    /// </remarks>
    public static class MontadorDeGrafo
    {
        private enum Extremo { Inicio, Fim, Meio }

        private sealed class Incidencia
        {
            public EixoDeParede Parede = null!;
            public double S;
            public Vetor2 Ponto;
            public Extremo Extremo;
        }

        public static GrafoDeNos Montar(IEnumerable<EixoDeParede> paredes, Tolerancias tolerancias)
        {
            var lista = (paredes ?? throw new ArgumentNullException(nameof(paredes))).ToList();
            var avisos = new List<string>();

            var repetidos = lista.GroupBy(p => p.Id).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            if (repetidos.Count > 0)
                throw new ArgumentException($"Paredes com Id repetido: {string.Join(", ", repetidos)}.");

            var senoParalelo = Math.Sin(tolerancias.ParalelismoGraus * Math.PI / 180.0);
            var incidencias = new List<Incidencia>();
            var extremosAtendidos = new HashSet<(string, Extremo)>();

            // 1–2. Interseções entre pares de eixos.
            for (var i = 0; i < lista.Count; i++)
            for (var j = i + 1; j < lista.Count; j++)
            {
                var a = lista[i];
                var b = lista[j];
                var cruz = a.Direcao.Vetorial(b.Direcao);

                if (Math.Abs(cruz) < senoParalelo)
                {
                    AvisarSeSobrepostas(a, b, tolerancias, avisos);
                    continue;
                }

                var delta = b.Inicio - a.Inicio;
                var sa = delta.Vetorial(b.Direcao) / cruz;
                var sb = delta.Vetorial(a.Direcao) / cruz;

                var alcanceA = b.EspessuraCm / 2.0 + tolerancias.PontaQuaseEncostadaCm;
                var alcanceB = a.EspessuraCm / 2.0 + tolerancias.PontaQuaseEncostadaCm;

                if (!Dentro(sa, a.ComprimentoCm, alcanceA) || !Dentro(sb, b.ComprimentoCm, alcanceB))
                    continue;

                var ponto = a.PontoEm(sa);

                var extremoA = ExtremoDe(sa, a.ComprimentoCm, alcanceA);
                var extremoB = ExtremoDe(sb, b.ComprimentoCm, alcanceB);

                incidencias.Add(new Incidencia { Parede = a, S = sa, Ponto = ponto, Extremo = extremoA });
                incidencias.Add(new Incidencia { Parede = b, S = sb, Ponto = ponto, Extremo = extremoB });

                if (extremoA != Extremo.Meio) extremosAtendidos.Add((a.Id, extremoA));
                if (extremoB != Extremo.Meio) extremosAtendidos.Add((b.Id, extremoB));
            }

            // 3. Pontas que não encostaram em nenhuma outra parede.
            foreach (var p in lista)
            {
                if (!extremosAtendidos.Contains((p.Id, Extremo.Inicio)))
                    incidencias.Add(new Incidencia { Parede = p, S = 0, Ponto = p.Inicio, Extremo = Extremo.Inicio });

                if (!extremosAtendidos.Contains((p.Id, Extremo.Fim)))
                    incidencias.Add(new Incidencia { Parede = p, S = p.ComprimentoCm, Ponto = p.Fim, Extremo = Extremo.Fim });
            }

            // 4. Agrupamento em nós.
            var grupos = Agrupar(incidencias, tolerancias.AgrupamentoDeNosCm);

            // 5. Braços e classificação.
            var nos = new List<No>();
            var posicoesPorParede = new Dictionary<string, List<(double s, No no)>>();

            foreach (var grupo in grupos)
            {
                var posicao = new Vetor2(grupo.Average(x => x.Ponto.X), grupo.Average(x => x.Ponto.Y));
                var bracos = new List<Braco>();

                foreach (var porParede in grupo.GroupBy(x => x.Parede.Id))
                {
                    var parede = porParede.First().Parede;
                    var terminando = porParede.Where(x => x.Extremo != Extremo.Meio).ToList();

                    if (terminando.Count > 0)
                    {
                        var extremo = terminando.GroupBy(x => x.Extremo).OrderByDescending(g => g.Count()).First().Key;
                        var s = terminando.Where(x => x.Extremo == extremo).Average(x => x.S);
                        var direcao = extremo == Extremo.Inicio ? parede.Direcao : -parede.Direcao;

                        bracos.Add(new Braco(parede.Id, direcao, paredeTermina: true, posicaoNaParedeCm: s));
                    }
                    else
                    {
                        var s = porParede.Average(x => x.S);

                        bracos.Add(new Braco(parede.Id, parede.Direcao, paredeTermina: false, posicaoNaParedeCm: s));
                        bracos.Add(new Braco(parede.Id, -parede.Direcao, paredeTermina: false, posicaoNaParedeCm: s));
                    }
                }

                var no = Classificar(nos.Count + 1, posicao, bracos, tolerancias.ParalelismoGraus);
                nos.Add(no);

                if (no.Tipo == TipoDeNo.Irregular)
                    avisos.Add($"Nó irregular em {no.Posicao} ({no.Bracos.Count} braços: {string.Join(", ", no.Paredes)}). Confira o encontro.");

                foreach (var braco in bracos.GroupBy(b => b.ParedeId).Select(g => g.First()))
                {
                    if (!posicoesPorParede.TryGetValue(braco.ParedeId, out var posicoes))
                    {
                        posicoes = new List<(double, No)>();
                        posicoesPorParede[braco.ParedeId] = posicoes;
                    }

                    posicoes.Add((braco.PosicaoNaParedeCm, no));
                }
            }

            // 6. Trechos de cada parede.
            var trechos = new List<TrechoDeParede>();

            foreach (var parede in lista)
            {
                var posicoes = posicoesPorParede[parede.Id].OrderBy(x => x.s).ToList();

                for (var k = 0; k + 1 < posicoes.Count; k++)
                {
                    var (s0, no0) = posicoes[k];
                    var (s1, no1) = posicoes[k + 1];

                    if (s1 - s0 < 1.0)
                    {
                        avisos.Add($"Parede {parede.Id}: dois nós a menos de 1 cm um do outro ({no0.Posicao} e {no1.Posicao}); trecho ignorado.");
                        continue;
                    }

                    trechos.Add(new TrechoDeParede(parede.Id, s0, s1, no0, no1));
                }
            }

            return new GrafoDeNos(nos, trechos, avisos);
        }

        private static bool Dentro(double s, double comprimento, double alcance)
            => s >= -alcance && s <= comprimento + alcance;

        private static Extremo ExtremoDe(double s, double comprimento, double alcance)
        {
            var pertoDoInicio = s <= alcance;
            var pertoDoFim = s >= comprimento - alcance;

            if (pertoDoInicio && pertoDoFim)
                return Math.Abs(s) <= Math.Abs(comprimento - s) ? Extremo.Inicio : Extremo.Fim;

            if (pertoDoInicio) return Extremo.Inicio;
            if (pertoDoFim) return Extremo.Fim;
            return Extremo.Meio;
        }

        /// <summary>Agrupa pontos próximos (encadeamento simples: A perto de B e B perto de C ⇒ mesmo grupo).</summary>
        private static List<List<Incidencia>> Agrupar(List<Incidencia> incidencias, double distancia)
        {
            var pai = Enumerable.Range(0, incidencias.Count).ToArray();

            int Raiz(int x)
            {
                while (pai[x] != x)
                {
                    pai[x] = pai[pai[x]];
                    x = pai[x];
                }
                return x;
            }

            for (var i = 0; i < incidencias.Count; i++)
            for (var j = i + 1; j < incidencias.Count; j++)
            {
                if (incidencias[i].Ponto.DistanciaAte(incidencias[j].Ponto) <= distancia)
                    pai[Raiz(i)] = Raiz(j);
            }

            return incidencias
                .Select((inc, indice) => (inc, raiz: Raiz(indice)))
                .GroupBy(x => x.raiz)
                .Select(g => g.Select(x => x.inc).ToList())
                .ToList();
        }

        private static No Classificar(int id, Vetor2 posicao, List<Braco> bracos, double toleranciaGraus)
        {
            bool Oposto(Braco a, Braco b) => Vetor2.AnguloEntreGraus(a.Direcao, b.Direcao) >= 180.0 - toleranciaGraus;
            bool Reto(Vetor2 a, Vetor2 b) => Math.Abs(Vetor2.AnguloEntreGraus(a, b) - 90.0) <= toleranciaGraus;

            switch (bracos.Count)
            {
                case 1:
                    return new No(id, posicao, bracos, TipoDeNo.PontaLivre);

                case 2:
                {
                    var angulo = Vetor2.AnguloEntreGraus(bracos[0].Direcao, bracos[1].Direcao);
                    var tipo = angulo >= 180.0 - toleranciaGraus ? TipoDeNo.Continuacao
                             : Math.Abs(angulo - 90.0) <= toleranciaGraus ? TipoDeNo.L
                             : TipoDeNo.LObliquo;

                    return new No(id, posicao, bracos, tipo, anguloGraus: angulo);
                }

                case 3:
                {
                    for (var i = 0; i < 3; i++)
                    for (var j = i + 1; j < 3; j++)
                    {
                        if (!Oposto(bracos[i], bracos[j]))
                            continue;

                        var pe = bracos[3 - i - j];
                        var cabeca = new[] { bracos[i].ParedeId, bracos[j].ParedeId }.Distinct().ToList();
                        var tipo = Reto(pe.Direcao, bracos[i].Direcao) ? TipoDeNo.T : TipoDeNo.TObliquo;

                        return new No(id, posicao, bracos, tipo, cabeca: cabeca, pe: pe.ParedeId);
                    }

                    return new No(id, posicao, bracos, TipoDeNo.Irregular);
                }

                case 4:
                {
                    // As três formas de dividir 4 braços em 2 pares.
                    var divisoes = new[] { (0, 1, 2, 3), (0, 2, 1, 3), (0, 3, 1, 2) };

                    foreach (var (a, b, c, d) in divisoes)
                    {
                        if (!Oposto(bracos[a], bracos[b]) || !Oposto(bracos[c], bracos[d]))
                            continue;

                        var tipo = Reto(bracos[a].Direcao, bracos[c].Direcao) ? TipoDeNo.Cruz : TipoDeNo.CruzObliqua;
                        return new No(id, posicao, bracos, tipo);
                    }

                    return new No(id, posicao, bracos, TipoDeNo.Irregular);
                }

                default:
                    return new No(id, posicao, bracos, TipoDeNo.Irregular);
            }
        }

        private static void AvisarSeSobrepostas(EixoDeParede a, EixoDeParede b, Tolerancias tolerancias, List<string> avisos)
        {
            // Paralelas: só interessam se estiverem na mesma linha e se sobrepondo (erro de modelagem).
            var distanciaEntreLinhas = Math.Abs((b.Inicio - a.Inicio).Vetorial(a.Direcao));
            if (distanciaEntreLinhas > tolerancias.AgrupamentoDeNosCm)
                return;

            var s0 = a.PosicaoDe(b.Inicio);
            var s1 = a.PosicaoDe(b.Fim);
            var sobreposicao = Math.Min(a.ComprimentoCm, Math.Max(s0, s1)) - Math.Max(0, Math.Min(s0, s1));

            if (sobreposicao > tolerancias.AgrupamentoDeNosCm)
                avisos.Add($"Paredes {a.Id} e {b.Id} sobrepostas em {sobreposicao:0.#} cm. Confira a modelagem.");
        }
    }
}
