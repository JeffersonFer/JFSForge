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

        public override string ToString() => $"{ParedeId} [{InicioNaLinhaCm:0.#}–{FimNaLinhaCm:0.#}]{(Invertido ? " invertido" : "")}";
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
        public IEnumerable<(No no, double posicaoNaLinhaCm)> NosInternos()
        {
            for (var indice = 0; indice + 1 < Partes.Count; indice++)
                yield return (Partes[indice].NoDeSaida, Partes[indice].FimNaLinhaCm);
        }

        public IEnumerable<string> Paredes => Partes.Select(parte => parte.ParedeId).Distinct();

        public Vetor2 PontoEm(double posicaoNaLinhaCm) => Origem + Direcao * posicaoNaLinhaCm;

        /// <summary>Parede dona da posição (a parte que contém a posição; fora da linha, a parte da ponta mais próxima).</summary>
        public string ParedeEm(double posicaoNaLinhaCm)
        {
            foreach (var parte in Partes)
                if (posicaoNaLinhaCm <= parte.FimNaLinhaCm)
                    return parte.ParedeId;

            return Partes[^1].ParedeId;
        }

        public override string ToString() => $"Linha {Id}: {string.Join(" | ", Partes)}";
    }

    /// <summary>Encadeia os trechos colineares do grafo em linhas de modulação.</summary>
    public static class MontadorDeLinhas
    {
        /// <summary>Uma das duas pontas de um trecho: o início (false) ou o fim (true) do eixo da parede.</summary>
        private readonly record struct PontaDeTrecho(TrechoDeParede Trecho, bool EhOFim);

        public static IReadOnlyList<LinhaDeModulacao> Montar(
            GrafoDeNos grafo,
            IReadOnlyDictionary<string, EixoDeParede> paredes,
            double toleranciaDeEspessuraCm)
        {
            // Ligações entre pontas de trechos que são braços opostos num mesmo nó (a linha continua de uma para a outra).
            var ligacoes = new Dictionary<PontaDeTrecho, PontaDeTrecho>();

            foreach (var no in grafo.Nos)
            {
                foreach (var (primeiroBraco, segundoBraco) in ParesDeBracosOpostos(no))
                {
                    var pontaDoPrimeiro = PontaDoTrechoDoBraco(grafo, paredes, no, primeiroBraco);
                    var pontaDoSegundo = PontaDoTrechoDoBraco(grafo, paredes, no, segundoBraco);

                    if (pontaDoPrimeiro == null || pontaDoSegundo == null)
                        continue;

                    var diferencaDeEspessura = Math.Abs(paredes[primeiroBraco.ParedeId].EspessuraCm - paredes[segundoBraco.ParedeId].EspessuraCm);
                    if (diferencaDeEspessura > toleranciaDeEspessuraCm)
                        continue;

                    ligacoes[pontaDoPrimeiro.Value] = pontaDoSegundo.Value;
                    ligacoes[pontaDoSegundo.Value] = pontaDoPrimeiro.Value;
                }
            }

            var trechosJaUsados = new HashSet<TrechoDeParede>();
            var linhas = new List<LinhaDeModulacao>();

            bool InicioLigado(TrechoDeParede trecho) => ligacoes.ContainsKey(new PontaDeTrecho(trecho, EhOFim: false));
            bool FimLigado(TrechoDeParede trecho) => ligacoes.ContainsKey(new PontaDeTrecho(trecho, EhOFim: true));

            // Começa pelos trechos com uma ponta sem ligação (são as pontas das cadeias).
            var trechosEmOrdemDeInicio = grafo.Trechos
                .OrderBy(trecho => InicioLigado(trecho) && FimLigado(trecho) ? 1 : 0)
                .ToList();

            foreach (var trechoInicial in trechosEmOrdemDeInicio)
            {
                if (trechosJaUsados.Contains(trechoInicial))
                    continue;

                // Se o início do trecho está ligado e o fim não, a linha começa pelo fim solto (percorre invertido).
                var percorreInvertido = InicioLigado(trechoInicial) && !FimLigado(trechoInicial);

                var partes = new List<ParteDaLinha>();
                var trechoAtual = trechoInicial;
                var posicaoNaLinha = 0.0;

                while (true)
                {
                    trechosJaUsados.Add(trechoAtual);
                    partes.Add(new ParteDaLinha(trechoAtual, percorreInvertido, posicaoNaLinha));
                    posicaoNaLinha += trechoAtual.ComprimentoCm;

                    // A linha sai pelo fim do eixo quando percorre no sentido normal, e pelo início quando invertida.
                    var pontaDeSaida = new PontaDeTrecho(trechoAtual, EhOFim: !percorreInvertido);
                    if (!ligacoes.TryGetValue(pontaDeSaida, out var pontaDeEntradaDoProximo) || trechosJaUsados.Contains(pontaDeEntradaDoProximo.Trecho))
                        break;

                    trechoAtual = pontaDeEntradaDoProximo.Trecho;
                    percorreInvertido = pontaDeEntradaDoProximo.EhOFim; // entrou pelo fim do eixo → percorre invertido
                }

                var primeiraParte = partes[0];
                var eixoDaPrimeira = paredes[primeiraParte.ParedeId];
                var direcaoDaLinha = primeiraParte.Invertido ? -eixoDaPrimeira.Direcao : eixoDaPrimeira.Direcao;

                linhas.Add(new LinhaDeModulacao(linhas.Count + 1, partes, primeiraParte.NoDeEntrada.Posicao, direcaoDaLinha, eixoDaPrimeira.EspessuraCm));
            }

            return linhas;
        }

        /// <summary>Pares de braços opostos que continuam a mesma linha no nó.</summary>
        private static IEnumerable<(Braco primeiro, Braco segundo)> ParesDeBracosOpostos(No no)
        {
            var bracos = no.Bracos;

            switch (no.Tipo)
            {
                case TipoDeNo.Continuacao:
                    yield return (bracos[0], bracos[1]);
                    break;

                case TipoDeNo.T:
                case TipoDeNo.TObliquo:
                {
                    var bracosDaCabeca = bracos.Where(braco => no.Cabeca.Contains(braco.ParedeId) && braco.ParedeId != no.Pe).ToList();
                    if (bracosDaCabeca.Count == 2)
                        yield return (bracosDaCabeca[0], bracosDaCabeca[1]);
                    break;
                }

                case TipoDeNo.Cruz:
                case TipoDeNo.CruzObliqua:
                {
                    var semPar = bracos.ToList();
                    while (semPar.Count >= 2)
                    {
                        var braco = semPar[0];
                        var maisOposto = semPar.Skip(1)
                            .OrderBy(outro => braco.Direcao.Ponto(outro.Direcao))
                            .First();

                        yield return (braco, maisOposto);
                        semPar.Remove(braco);
                        semPar.Remove(maisOposto);
                    }
                    break;
                }
            }
        }

        /// <summary>O trecho da parede do braço que sai do nó na direção do braço, e qual ponta dele toca o nó.</summary>
        private static PontaDeTrecho? PontaDoTrechoDoBraco(GrafoDeNos grafo, IReadOnlyDictionary<string, EixoDeParede> paredes, No no, Braco braco)
        {
            var eixo = paredes[braco.ParedeId];
            var bracoNoSentidoDoEixo = braco.Direcao.Ponto(eixo.Direcao) > 0;

            foreach (var trecho in grafo.TrechosDaParede(braco.ParedeId))
            {
                if (bracoNoSentidoDoEixo && trecho.NoInicio == no) return new PontaDeTrecho(trecho, EhOFim: false);
                if (!bracoNoSentidoDoEixo && trecho.NoFim == no) return new PontaDeTrecho(trecho, EhOFim: true);
            }

            return null;
        }
    }
}
