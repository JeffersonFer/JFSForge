using JFSForge.Core.PrimeiraFiada.Geometria;

namespace JFSForge.Core.PrimeiraFiada.Nos
{
    /// <summary>Um trecho de parede dentro de uma linha de modulação, já na coordenada da linha.</summary>
    public sealed class ParteDaLinha
    {
        public TrechoDeParede Trecho { get; }

        /// <summary>True se a linha percorre o trecho no sentido contrário ao eixo da parede.</summary>
        public bool Invertido { get; }

        /// <summary>Posição do início e do fim do trecho na coordenada da linha (cm).</summary>
        public double InicioNaLinhaCm { get; }
        public double FimNaLinhaCm { get; }

        public string ParedeId => Trecho.ParedeId;

        /// <summary>Nó por onde a linha entra neste trecho.</summary>
        public No NoDeEntrada => Invertido ? Trecho.NoFim : Trecho.NoInicio;

        /// <summary>Nó por onde a linha sai deste trecho.</summary>
        public No NoDeSaida => Invertido ? Trecho.NoInicio : Trecho.NoFim;

        public ParteDaLinha(TrechoDeParede trecho, bool invertido, double inicioNaLinhaCm)
        {
            Trecho = trecho;
            Invertido = invertido;
            InicioNaLinhaCm = inicioNaLinhaCm;
            FimNaLinhaCm = inicioNaLinhaCm + trecho.ComprimentoCm;
        }

        public override string ToString() => $"{ParedeId} [{InicioNaLinhaCm:0.#}–{FimNaLinhaCm:0.#}]{(Invertido ? " inv" : "")}";
    }

    /// <summary>
    /// Sequência de trechos colineares ligados por nós em que eles são braços opostos
    /// (continuação, cabeça de T, par de uma cruz). É a unidade que a fiada percorre sem interrupção de geometria:
    /// uma parede dividida, ou duas paredes que formam a cabeça de um T, são moduladas como uma linha só.
    /// </summary>
    public sealed class LinhaDeModulacao
    {
        public int Id { get; }
        public IReadOnlyList<ParteDaLinha> Partes { get; }

        /// <summary>Ponto da linha na coordenada 0 (o nó de início).</summary>
        public Vetor2 Origem { get; }

        /// <summary>Direção unitária da linha.</summary>
        public Vetor2 Direcao { get; }

        public double EspessuraCm { get; }

        public LinhaDeModulacao(int id, IReadOnlyList<ParteDaLinha> partes, Vetor2 origem, Vetor2 direcao, double espessuraCm)
        {
            Id = id;
            Partes = partes;
            Origem = origem;
            Direcao = direcao;
            EspessuraCm = espessuraCm;
        }

        public double ComprimentoCm => Partes[^1].FimNaLinhaCm;

        public No NoInicial => Partes[0].NoDeEntrada;
        public No NoFinal => Partes[^1].NoDeSaida;

        /// <summary>Nós internos (entre partes consecutivas), com a posição na linha.</summary>
        public IEnumerable<(No no, double posicaoCm)> NosInternos()
        {
            for (var i = 0; i + 1 < Partes.Count; i++)
                yield return (Partes[i].NoDeSaida, Partes[i].FimNaLinhaCm);
        }

        public IEnumerable<string> Paredes => Partes.Select(p => p.ParedeId).Distinct();

        public Vetor2 PontoEm(double posicaoCm) => Origem + Direcao * posicaoCm;

        /// <summary>Parede dona da posição (a parte que contém a posição; fora da linha, a parte da ponta mais próxima).</summary>
        public string ParedeEm(double posicaoCm)
        {
            foreach (var parte in Partes)
                if (posicaoCm <= parte.FimNaLinhaCm)
                    return parte.ParedeId;

            return Partes[^1].ParedeId;
        }

        public override string ToString() => $"Linha {Id}: {string.Join(" | ", Partes)}";
    }

    /// <summary>Encadeia os trechos colineares do grafo em linhas de modulação.</summary>
    public static class MontadorDeLinhas
    {
        public static IReadOnlyList<LinhaDeModulacao> Montar(
            GrafoDeNos grafo,
            IReadOnlyDictionary<string, EixoDeParede> paredes,
            double toleranciaEspessuraCm)
        {
            // Ligações: (trecho, extremidade) ↔ (trecho, extremidade), quando os dois braços são opostos no mesmo nó.
            var ligacoes = new Dictionary<(TrechoDeParede, bool fim), (TrechoDeParede, bool fim)>();

            foreach (var no in grafo.Nos)
            {
                foreach (var (a, b) in ParesOpostos(no))
                {
                    var ta = TrechoDoBraco(grafo, paredes, no, a);
                    var tb = TrechoDoBraco(grafo, paredes, no, b);

                    if (ta == null || tb == null)
                        continue;

                    if (Math.Abs(paredes[a.ParedeId].EspessuraCm - paredes[b.ParedeId].EspessuraCm) > toleranciaEspessuraCm)
                        continue;

                    ligacoes[ta.Value] = tb.Value;
                    ligacoes[tb.Value] = ta.Value;
                }
            }

            var usados = new HashSet<TrechoDeParede>();
            var linhas = new List<LinhaDeModulacao>();

            // Começa pelos trechos com uma ponta sem ligação (início de cadeia).
            var ordem = grafo.Trechos
                .OrderBy(t => ligacoes.ContainsKey((t, false)) && ligacoes.ContainsKey((t, true)) ? 1 : 0)
                .ToList();

            foreach (var inicial in ordem)
            {
                if (usados.Contains(inicial))
                    continue;

                // Sentido: se o início do trecho está ligado e o fim não, percorre invertido (começando pelo fim solto).
                var invertido = ligacoes.ContainsKey((inicial, false)) && !ligacoes.ContainsKey((inicial, true));

                var partes = new List<ParteDaLinha>();
                var atual = inicial;
                var inv = invertido;
                var posicao = 0.0;

                while (true)
                {
                    usados.Add(atual);
                    partes.Add(new ParteDaLinha(atual, inv, posicao));
                    posicao += atual.ComprimentoCm;

                    // Sai pela extremidade "fim" se não invertido, "início" se invertido.
                    var saida = (atual, !inv);
                    if (!ligacoes.TryGetValue(saida, out var proxima) || usados.Contains(proxima.Item1))
                        break;

                    atual = proxima.Item1;
                    inv = proxima.fim; // entrou pelo fim → percorre invertido
                }

                var primeira = partes[0];
                var eixo = paredes[primeira.ParedeId];
                var direcao = primeira.Invertido ? -eixo.Direcao : eixo.Direcao;
                var origem = primeira.NoDeEntrada.Posicao;

                linhas.Add(new LinhaDeModulacao(linhas.Count + 1, partes, origem, direcao, eixo.EspessuraCm));
            }

            return linhas;
        }

        /// <summary>Pares de braços opostos que continuam a mesma linha no nó.</summary>
        private static IEnumerable<(Braco, Braco)> ParesOpostos(No no)
        {
            var b = no.Bracos;

            switch (no.Tipo)
            {
                case TipoDeNo.Continuacao:
                    yield return (b[0], b[1]);
                    break;

                case TipoDeNo.T:
                case TipoDeNo.TObliquo:
                {
                    var cabeca = b.Where(x => no.Cabeca.Contains(x.ParedeId) && x.ParedeId != no.Pe).ToList();
                    if (cabeca.Count == 2)
                        yield return (cabeca[0], cabeca[1]);
                    break;
                }

                case TipoDeNo.Cruz:
                case TipoDeNo.CruzObliqua:
                {
                    var restantes = b.ToList();
                    while (restantes.Count >= 2)
                    {
                        var primeiro = restantes[0];
                        var oposto = restantes.Skip(1)
                            .OrderBy(x => primeiro.Direcao.Ponto(x.Direcao))
                            .First();

                        yield return (primeiro, oposto);
                        restantes.Remove(primeiro);
                        restantes.Remove(oposto);
                    }
                    break;
                }
            }
        }

        /// <summary>O trecho da parede do braço que sai do nó na direção do braço, e qual extremidade dele toca o nó.</summary>
        private static (TrechoDeParede, bool fim)? TrechoDoBraco(GrafoDeNos grafo, IReadOnlyDictionary<string, EixoDeParede> paredes, No no, Braco braco)
        {
            var eixo = paredes[braco.ParedeId];
            var paraFrente = braco.Direcao.Ponto(eixo.Direcao) > 0;

            foreach (var trecho in grafo.TrechosDaParede(braco.ParedeId))
            {
                if (paraFrente && trecho.NoInicio == no) return (trecho, false);
                if (!paraFrente && trecho.NoFim == no) return (trecho, true);
            }

            return null;
        }
    }
}
