using JFSForge.Core.PrimeiraFiada.Geometria;

namespace JFSForge.Core.PrimeiraFiada.Nos
{
    /// <summary>
    /// Paredes do perímetro externo de uma planta (um pavimento), a partir do grafo de nós.
    /// </summary>
    /// <remarks>
    /// Os trechos do grafo são arestas de um grafo plano. Percorrendo as faces (sempre virando para a aresta mais à
    /// direita em cada nó), as faces internas (ambientes) saem no sentido anti-horário, com área positiva, e a face
    /// externa de cada conjunto de paredes ligadas sai no sentido horário, com a menor área. As paredes que aparecem nessa
    /// face são as do perímetro. Um conjunto de paredes que fica inteiro dentro de outro (ex.: um núcleo solto no meio)
    /// não tem perímetro próprio: as paredes dele são internas. Paredes soltas, sem encostar em nada, contam como
    /// externas (as duas faces ficam expostas).
    /// </remarks>
    public static class DetectorDePerimetro
    {
        /// <summary>Ids das paredes que têm algum trecho no perímetro externo.</summary>
        public static IReadOnlySet<string> ParedesExternas(GrafoDeNos grafo)
            => TrechosExternos(grafo).Select(trecho => trecho.ParedeId).ToHashSet();

        /// <summary>
        /// Faixas externas de cada parede com algum trecho no perímetro: trechos externos vizinhos juntos, na ordem do
        /// eixo. Uma parede inteira no perímetro tem uma faixa só, de ponta a ponta.
        /// </summary>
        public static IReadOnlyDictionary<string, IReadOnlyList<FaixaExterna>> FaixasExternas(GrafoDeNos grafo)
        {
            var externos = TrechosExternos(grafo).ToHashSet();
            var faixas = new Dictionary<string, IReadOnlyList<FaixaExterna>>();

            foreach (var paredeId in externos.Select(trecho => trecho.ParedeId).Distinct())
            {
                var trechos = grafo.TrechosDaParede(paredeId);
                var daParede = new List<FaixaExterna>();
                TrechoDeParede? primeiro = null;

                for (var i = 0; i < trechos.Count; i++)
                {
                    if (!externos.Contains(trechos[i]))
                        continue;

                    primeiro ??= trechos[i];

                    // Fecha a faixa no último trecho externo de uma sequência.
                    var ultimo = i == trechos.Count - 1;
                    if (ultimo || !externos.Contains(trechos[i + 1]))
                    {
                        var inicioNaPonta = primeiro == trechos[0];
                        var divisas = (inicioNaPonta ? Enumerable.Empty<string>() : primeiro.NoInicio.Paredes)
                            .Concat(ultimo ? Enumerable.Empty<string>() : trechos[i].NoFim.Paredes)
                            .Where(id => id != paredeId)
                            .Distinct()
                            .ToList();

                        daParede.Add(new FaixaExterna(primeiro.InicioCm, trechos[i].FimCm, inicioNaPonta, ultimo, divisas));
                        primeiro = null;
                    }
                }

                faixas[paredeId] = daParede;
            }

            return faixas;
        }

        /// <summary>Trechos (entre nós) que estão no perímetro externo.</summary>
        public static IReadOnlyList<TrechoDeParede> TrechosExternos(GrafoDeNos grafo)
        {
            var arestas = grafo.Trechos.Where(trecho => trecho.NoInicio.Id != trecho.NoFim.Id).ToList();
            var externas = new List<TrechoDeParede>();
            if (arestas.Count == 0)
                return externas;

            var posicoes = grafo.Nos.ToDictionary(no => no.Id, no => no.Posicao);

            // Meia-aresta h: arestas[h / 2], de NoInicio para NoFim se h é par; ao contrário se ímpar. A gêmea é h ^ 1.
            int Origem(int h) => h % 2 == 0 ? arestas[h / 2].NoInicio.Id : arestas[h / 2].NoFim.Id;
            int Destino(int h) => Origem(h ^ 1);

            // Meias-arestas que saem de cada nó, em ordem anti-horária.
            var saidas = Enumerable.Range(0, arestas.Count * 2)
                .GroupBy(Origem)
                .ToDictionary(grupo => grupo.Key, grupo => grupo
                    .OrderBy(h => Angulo(posicoes[Destino(h)] - posicoes[Origem(h)]))
                    .ToList());

            // Próxima meia-aresta da face: no destino, a que vem logo antes da volta (gêmea) na ordem anti-horária.
            int Proxima(int h)
            {
                var noAtual = saidas[Destino(h)];
                var indiceDaVolta = noAtual.IndexOf(h ^ 1);
                return noAtual[(indiceDaVolta - 1 + noAtual.Count) % noAtual.Count];
            }

            var componente = Componentes(arestas, posicoes.Keys);

            // Percorre todas as faces.
            var visitada = new bool[arestas.Count * 2];
            var faces = new List<(int componente, double area, List<int> meiasArestas)>();
            for (var inicio = 0; inicio < visitada.Length; inicio++)
            {
                if (visitada[inicio])
                    continue;

                var meiasArestas = new List<int>();
                var areaDupla = 0.0;
                var h = inicio;
                while (!visitada[h])
                {
                    visitada[h] = true;
                    meiasArestas.Add(h);
                    areaDupla += posicoes[Origem(h)].Vetorial(posicoes[Destino(h)]);
                    h = Proxima(h);
                }

                faces.Add((componente[Origem(inicio)], areaDupla / 2, meiasArestas));
            }

            // Face externa de cada componente: a de menor área (horária; numa parede solta, área zero).
            var externasPorComponente = faces
                .GroupBy(face => face.componente)
                .Select(grupo => grupo.OrderBy(face => face.area).First())
                .ToList();

            foreach (var face in externasPorComponente)
            {
                var pontoDoComponente = posicoes[Origem(face.meiasArestas[0])];
                var dentroDeOutro = externasPorComponente
                    .Where(outra => outra.componente != face.componente)
                    .Any(outra => DentroDoContorno(pontoDoComponente, outra.meiasArestas.Select(h => posicoes[Origem(h)]).ToList()));

                if (dentroDeOutro)
                    continue;

                externas.AddRange(face.meiasArestas.Select(h => arestas[h / 2]));
            }

            return externas.Distinct().ToList();
        }

        /// <summary>Ângulo da direção em radianos, de 0 a 2π.</summary>
        private static double Angulo(Vetor2 direcao)
        {
            var angulo = Math.Atan2(direcao.Y, direcao.X);
            return angulo < 0 ? angulo + 2 * Math.PI : angulo;
        }

        /// <summary>Componente (conjunto de paredes ligadas) de cada nó.</summary>
        private static Dictionary<int, int> Componentes(List<TrechoDeParede> arestas, IEnumerable<int> nos)
        {
            var pai = nos.ToDictionary(no => no, no => no);
            int Raiz(int no) => pai[no] == no ? no : pai[no] = Raiz(pai[no]);

            foreach (var aresta in arestas)
                pai[Raiz(aresta.NoInicio.Id)] = Raiz(aresta.NoFim.Id);

            return pai.Keys.ToDictionary(no => no, Raiz);
        }

        /// <summary>Ponto dentro do contorno (raio para a direita). Arestas percorridas ida e volta se anulam.</summary>
        private static bool DentroDoContorno(Vetor2 ponto, List<Vetor2> contorno)
        {
            var dentro = false;
            for (int i = 0, j = contorno.Count - 1; i < contorno.Count; j = i++)
            {
                var a = contorno[i];
                var b = contorno[j];
                if ((a.Y > ponto.Y) != (b.Y > ponto.Y) && ponto.X < (b.X - a.X) * (ponto.Y - a.Y) / (b.Y - a.Y) + a.X)
                    dentro = !dentro;
            }

            return dentro;
        }
    }
}
