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

        /// <summary>Um ponto em que uma parede encontra outra (ou uma ponta solta), antes de virar nó.</summary>
        private sealed class Incidencia
        {
            public EixoDeParede Parede = null!;

            /// <summary>Posição do ponto ao longo do eixo da parede (cm a partir do início do eixo).</summary>
            public double PosicaoNaParede;

            public Vetor2 Ponto;
            public Extremo Extremo;
        }

        public static GrafoDeNos Montar(IEnumerable<EixoDeParede> paredes, Tolerancias tolerancias)
        {
            var listaDeParedes = (paredes ?? throw new ArgumentNullException(nameof(paredes))).ToList();
            var avisos = new List<string>();

            var idsRepetidos = listaDeParedes.GroupBy(parede => parede.Id).Where(grupo => grupo.Count() > 1).Select(grupo => grupo.Key).ToList();
            if (idsRepetidos.Count > 0)
                throw new ArgumentException($"Paredes com Id repetido: {string.Join(", ", idsRepetidos)}.");

            var senoMinimoParaNaoSerParalela = Math.Sin(tolerancias.ParalelismoGraus * Math.PI / 180.0);
            var incidencias = new List<Incidencia>();
            var extremosQueEncostaram = new HashSet<(string paredeId, Extremo extremo)>();

            // 1–2. Interseções entre pares de eixos.
            for (var indiceA = 0; indiceA < listaDeParedes.Count; indiceA++)
            for (var indiceB = indiceA + 1; indiceB < listaDeParedes.Count; indiceB++)
            {
                var paredeA = listaDeParedes[indiceA];
                var paredeB = listaDeParedes[indiceB];
                var produtoVetorialDasDirecoes = paredeA.Direcao.Vetorial(paredeB.Direcao);

                if (Math.Abs(produtoVetorialDasDirecoes) < senoMinimoParaNaoSerParalela)
                {
                    AvisarSeSobrepostas(paredeA, paredeB, tolerancias, avisos);
                    continue;
                }

                // Interseção das retas: InicioA + DirecaoA·posicaoNaA = InicioB + DirecaoB·posicaoNaB.
                var deInicioAParaInicioB = paredeB.Inicio - paredeA.Inicio;
                var posicaoNaA = deInicioAParaInicioB.Vetorial(paredeB.Direcao) / produtoVetorialDasDirecoes;
                var posicaoNaB = deInicioAParaInicioB.Vetorial(paredeA.Direcao) / produtoVetorialDasDirecoes;

                var alcanceNaA = paredeB.EspessuraCm / 2.0 + tolerancias.PontaQuaseEncostadaCm;
                var alcanceNaB = paredeA.EspessuraCm / 2.0 + tolerancias.PontaQuaseEncostadaCm;

                if (!DentroDaParede(posicaoNaA, paredeA.ComprimentoCm, alcanceNaA) || !DentroDaParede(posicaoNaB, paredeB.ComprimentoCm, alcanceNaB))
                    continue;

                var pontoDeEncontro = paredeA.PontoEm(posicaoNaA);

                var extremoNaA = ExtremoDe(posicaoNaA, paredeA.ComprimentoCm, alcanceNaA);
                var extremoNaB = ExtremoDe(posicaoNaB, paredeB.ComprimentoCm, alcanceNaB);

                incidencias.Add(new Incidencia { Parede = paredeA, PosicaoNaParede = posicaoNaA, Ponto = pontoDeEncontro, Extremo = extremoNaA });
                incidencias.Add(new Incidencia { Parede = paredeB, PosicaoNaParede = posicaoNaB, Ponto = pontoDeEncontro, Extremo = extremoNaB });

                if (extremoNaA != Extremo.Meio) extremosQueEncostaram.Add((paredeA.Id, extremoNaA));
                if (extremoNaB != Extremo.Meio) extremosQueEncostaram.Add((paredeB.Id, extremoNaB));
            }

            // 3. Pontas que não encostaram em nenhuma outra parede.
            foreach (var parede in listaDeParedes)
            {
                if (!extremosQueEncostaram.Contains((parede.Id, Extremo.Inicio)))
                    incidencias.Add(new Incidencia { Parede = parede, PosicaoNaParede = 0, Ponto = parede.Inicio, Extremo = Extremo.Inicio });

                if (!extremosQueEncostaram.Contains((parede.Id, Extremo.Fim)))
                    incidencias.Add(new Incidencia { Parede = parede, PosicaoNaParede = parede.ComprimentoCm, Ponto = parede.Fim, Extremo = Extremo.Fim });
            }

            // 4. Agrupamento em nós.
            var grupos = AgruparPontosProximos(incidencias, tolerancias.AgrupamentoDeNosCm);

            // 5. Braços e classificação.
            var nos = new List<No>();
            var nosAoLongoDeCadaParede = new Dictionary<string, List<(double posicaoNaParede, No no)>>();

            foreach (var grupo in grupos)
            {
                var posicaoDoNo = new Vetor2(grupo.Average(incidencia => incidencia.Ponto.X), grupo.Average(incidencia => incidencia.Ponto.Y));
                var bracos = new List<Braco>();

                foreach (var incidenciasDaParede in grupo.GroupBy(incidencia => incidencia.Parede.Id))
                {
                    var parede = incidenciasDaParede.First().Parede;
                    var nasPontas = incidenciasDaParede.Where(incidencia => incidencia.Extremo != Extremo.Meio).ToList();

                    if (nasPontas.Count > 0)
                    {
                        var extremo = nasPontas.GroupBy(incidencia => incidencia.Extremo).OrderByDescending(porExtremo => porExtremo.Count()).First().Key;
                        var posicaoNaParede = nasPontas.Where(incidencia => incidencia.Extremo == extremo).Average(incidencia => incidencia.PosicaoNaParede);
                        var direcaoSaindoDoNo = extremo == Extremo.Inicio ? parede.Direcao : -parede.Direcao;

                        bracos.Add(new Braco(parede.Id, direcaoSaindoDoNo, paredeTermina: true, posicaoNaParedeCm: posicaoNaParede));
                    }
                    else
                    {
                        var posicaoNaParede = incidenciasDaParede.Average(incidencia => incidencia.PosicaoNaParede);

                        bracos.Add(new Braco(parede.Id, parede.Direcao, paredeTermina: false, posicaoNaParedeCm: posicaoNaParede));
                        bracos.Add(new Braco(parede.Id, -parede.Direcao, paredeTermina: false, posicaoNaParedeCm: posicaoNaParede));
                    }
                }

                var no = Classificar(nos.Count + 1, posicaoDoNo, bracos, tolerancias.ParalelismoGraus);
                nos.Add(no);

                if (no.Tipo == TipoDeNo.Irregular)
                    avisos.Add($"Nó irregular em {no.Posicao} ({no.Bracos.Count} braços: {string.Join(", ", no.Paredes)}). Confira o encontro.");

                foreach (var braco in bracos.GroupBy(braco => braco.ParedeId).Select(porParede => porParede.First()))
                {
                    if (!nosAoLongoDeCadaParede.TryGetValue(braco.ParedeId, out var nosDaParede))
                    {
                        nosDaParede = new List<(double, No)>();
                        nosAoLongoDeCadaParede[braco.ParedeId] = nosDaParede;
                    }

                    nosDaParede.Add((braco.PosicaoNaParedeCm, no));
                }
            }

            // 6. Trechos de cada parede.
            var trechos = new List<TrechoDeParede>();

            foreach (var parede in listaDeParedes)
            {
                var nosEmOrdem = nosAoLongoDeCadaParede[parede.Id].OrderBy(item => item.posicaoNaParede).ToList();

                for (var indice = 0; indice + 1 < nosEmOrdem.Count; indice++)
                {
                    var (posicaoDoNoAnterior, noAnterior) = nosEmOrdem[indice];
                    var (posicaoDoNoSeguinte, noSeguinte) = nosEmOrdem[indice + 1];

                    if (posicaoDoNoSeguinte - posicaoDoNoAnterior < 1.0)
                    {
                        avisos.Add($"Parede {parede.Id}: dois nós a menos de 1 cm um do outro ({noAnterior.Posicao} e {noSeguinte.Posicao}); trecho ignorado.");
                        continue;
                    }

                    trechos.Add(new TrechoDeParede(parede.Id, posicaoDoNoAnterior, posicaoDoNoSeguinte, noAnterior, noSeguinte));
                }
            }

            return new GrafoDeNos(nos, trechos, avisos);
        }

        private static bool DentroDaParede(double posicaoNaParede, double comprimento, double alcance)
            => posicaoNaParede >= -alcance && posicaoNaParede <= comprimento + alcance;

        private static Extremo ExtremoDe(double posicaoNaParede, double comprimento, double alcance)
        {
            var pertoDoInicio = posicaoNaParede <= alcance;
            var pertoDoFim = posicaoNaParede >= comprimento - alcance;

            if (pertoDoInicio && pertoDoFim)
                return Math.Abs(posicaoNaParede) <= Math.Abs(comprimento - posicaoNaParede) ? Extremo.Inicio : Extremo.Fim;

            if (pertoDoInicio) return Extremo.Inicio;
            if (pertoDoFim) return Extremo.Fim;
            return Extremo.Meio;
        }

        /// <summary>
        /// Agrupa pontos próximos. O agrupamento é encadeado: se A está perto de B e B perto de C, os três ficam juntos.
        /// Usa a técnica de "conjuntos disjuntos": cada ponto aponta para um representante do seu grupo.
        /// </summary>
        private static List<List<Incidencia>> AgruparPontosProximos(List<Incidencia> incidencias, double distanciaMaxima)
        {
            var representante = Enumerable.Range(0, incidencias.Count).ToArray();

            int RepresentanteDoGrupo(int indice)
            {
                while (representante[indice] != indice)
                {
                    representante[indice] = representante[representante[indice]];
                    indice = representante[indice];
                }
                return indice;
            }

            for (var indiceA = 0; indiceA < incidencias.Count; indiceA++)
            for (var indiceB = indiceA + 1; indiceB < incidencias.Count; indiceB++)
            {
                if (incidencias[indiceA].Ponto.DistanciaAte(incidencias[indiceB].Ponto) <= distanciaMaxima)
                    representante[RepresentanteDoGrupo(indiceA)] = RepresentanteDoGrupo(indiceB);
            }

            return incidencias
                .Select((incidencia, indice) => (incidencia, grupo: RepresentanteDoGrupo(indice)))
                .GroupBy(item => item.grupo)
                .Select(grupo => grupo.Select(item => item.incidencia).ToList())
                .ToList();
        }

        private static No Classificar(int id, Vetor2 posicao, List<Braco> bracos, double toleranciaGraus)
        {
            bool SaoOpostos(Braco primeiro, Braco segundo)
                => Vetor2.AnguloEntreGraus(primeiro.Direcao, segundo.Direcao) >= 180.0 - toleranciaGraus;

            bool SaoPerpendiculares(Vetor2 primeiraDirecao, Vetor2 segundaDirecao)
                => Math.Abs(Vetor2.AnguloEntreGraus(primeiraDirecao, segundaDirecao) - 90.0) <= toleranciaGraus;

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
                    for (var indiceA = 0; indiceA < 3; indiceA++)
                    for (var indiceB = indiceA + 1; indiceB < 3; indiceB++)
                    {
                        if (!SaoOpostos(bracos[indiceA], bracos[indiceB]))
                            continue;

                        var bracoDoPe = bracos[3 - indiceA - indiceB];
                        var paredesDaCabeca = new[] { bracos[indiceA].ParedeId, bracos[indiceB].ParedeId }.Distinct().ToList();
                        var tipo = SaoPerpendiculares(bracoDoPe.Direcao, bracos[indiceA].Direcao) ? TipoDeNo.T : TipoDeNo.TObliquo;

                        return new No(id, posicao, bracos, tipo, cabeca: paredesDaCabeca, pe: bracoDoPe.ParedeId);
                    }

                    return new No(id, posicao, bracos, TipoDeNo.Irregular);
                }

                case 4:
                {
                    // As três formas de dividir 4 braços em 2 pares.
                    var formasDeParear = new[] { (0, 1, 2, 3), (0, 2, 1, 3), (0, 3, 1, 2) };

                    foreach (var (primeiroDoPar1, segundoDoPar1, primeiroDoPar2, segundoDoPar2) in formasDeParear)
                    {
                        if (!SaoOpostos(bracos[primeiroDoPar1], bracos[segundoDoPar1]) || !SaoOpostos(bracos[primeiroDoPar2], bracos[segundoDoPar2]))
                            continue;

                        var tipo = SaoPerpendiculares(bracos[primeiroDoPar1].Direcao, bracos[primeiroDoPar2].Direcao) ? TipoDeNo.Cruz : TipoDeNo.CruzObliqua;
                        return new No(id, posicao, bracos, tipo);
                    }

                    return new No(id, posicao, bracos, TipoDeNo.Irregular);
                }

                default:
                    return new No(id, posicao, bracos, TipoDeNo.Irregular);
            }
        }

        private static void AvisarSeSobrepostas(EixoDeParede paredeA, EixoDeParede paredeB, Tolerancias tolerancias, List<string> avisos)
        {
            // Paralelas: só interessam se estiverem na mesma linha e se sobrepondo (erro de modelagem).
            var distanciaEntreAsRetas = Math.Abs((paredeB.Inicio - paredeA.Inicio).Vetorial(paredeA.Direcao));
            if (distanciaEntreAsRetas > tolerancias.AgrupamentoDeNosCm)
                return;

            var inicioDeBNaA = paredeA.PosicaoDe(paredeB.Inicio);
            var fimDeBNaA = paredeA.PosicaoDe(paredeB.Fim);
            var sobreposicao = Math.Min(paredeA.ComprimentoCm, Math.Max(inicioDeBNaA, fimDeBNaA)) - Math.Max(0, Math.Min(inicioDeBNaA, fimDeBNaA));

            if (sobreposicao > tolerancias.AgrupamentoDeNosCm)
                avisos.Add($"Paredes {paredeA.Id} e {paredeB.Id} sobrepostas em {sobreposicao:0.#} cm. Confira a modelagem.");
        }
    }
}
