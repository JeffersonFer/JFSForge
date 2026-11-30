namespace JFSForge.Core.PrimeiraFiada.Linhas
{
    /// <summary>
    /// Uma linha (família) de blocos: espessura, módulo, junta e as peças disponíveis (a altura da fiada fica na configuração).
    /// Cada linha é declarada num arquivo próprio (ex.: <see cref="Linha14x39"/>) e registrada em <see cref="RegistroDeLinhas"/> (D14).
    /// </summary>
    /// <remarks>
    /// Todas as medidas em centímetros. Os comprimentos das peças são nominais (sem a junta).
    /// </remarks>
    public sealed class LinhaDeBlocos
    {
        /// <summary>Identificador estável usado em configurações gravadas (ex.: "14x39"). Não mudar depois de publicado.</summary>
        public string Id { get; }

        public string Nome { get; }

        /// <summary>Espessura do bloco, que deve coincidir com a largura do núcleo da parede (D3).</summary>
        public double EspessuraCm { get; }

        /// <summary>Módulo horizontal (bloco inteiro + junta).</summary>
        public int ModuloCm { get; }

        /// <summary>Espessura nominal da junta de argamassa.</summary>
        public int JuntaCm { get; }

        public IReadOnlyList<PecaDaLinha> Pecas { get; }

        /// <summary>Custo de cada peça conforme o lugar no trecho (a "tabela de preferência" das peças).</summary>
        public TabelaDeCustoDasPecas CustoDasPecas { get; init; } = new(new Dictionary<int, CustoDaPeca>());

        /// <summary>Pesos das regras que não dependem de uma peça (por peça usada, folga, amarração).</summary>
        public PesosDaLinha Pesos { get; init; } = new();

        /// <summary>Limites do gerador de candidatos (quantas combinações testar).</summary>
        public LimitesDoGerador Limites { get; init; } = new();

        /// <summary>
        /// Pares de peças que, lado a lado, viram uma peça só (D25; linha 14 × 39: 34 + 4 = 39, porque 34 + 1 + 4 = 39).
        /// Aplicadas em todo candidato (<see cref="Modulacao.Candidato"/>), em qualquer ordem do par.
        /// </summary>
        public IReadOnlyList<FusaoDePecas> Fusoes { get; init; } = Array.Empty<FusaoDePecas>();

        /// <summary>Regras que só valem para esta linha (somadas às regras gerais).</summary>
        public IReadOnlyList<Regras.IRegraDeModulacao> RegrasProprias { get; }

        /// <summary>Ids de regras gerais que não se aplicam a esta linha.</summary>
        public IReadOnlyCollection<string> RegrasGeraisDesligadas { get; }

        public LinhaDeBlocos(
            string id,
            string nome,
            double espessuraCm,
            int moduloCm,
            int juntaCm,
            IEnumerable<PecaDaLinha> pecas,
            IEnumerable<Regras.IRegraDeModulacao>? regrasProprias = null,
            IEnumerable<string>? regrasGeraisDesligadas = null)
        {
            RegrasProprias = (regrasProprias ?? Enumerable.Empty<Regras.IRegraDeModulacao>()).ToList();
            RegrasGeraisDesligadas = new HashSet<string>(regrasGeraisDesligadas ?? Enumerable.Empty<string>());

            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("A linha precisa de um Id.", nameof(id));

            var listaDePecas = (pecas ?? throw new ArgumentNullException(nameof(pecas))).ToList();

            if (listaDePecas.Count == 0)
                throw new ArgumentException("A linha precisa de pelo menos uma peça.", nameof(pecas));

            var repetidas = listaDePecas.GroupBy(peca => peca.ComprimentoCm).Where(grupo => grupo.Count() > 1).Select(grupo => grupo.Key).ToList();
            if (repetidas.Count > 0)
                throw new ArgumentException($"Comprimentos repetidos na linha {id}: {string.Join(", ", repetidas)}.", nameof(pecas));

            if (!listaDePecas.Any(peca => peca.Cumpre(PapelPeca.Inteiro)))
                throw new ArgumentException($"A linha {id} precisa de uma peça com papel Inteiro.", nameof(pecas));

            Id = id;
            Nome = nome;
            EspessuraCm = espessuraCm;
            ModuloCm = moduloCm;
            JuntaCm = juntaCm;
            Pecas = listaDePecas.OrderByDescending(peca => peca.ComprimentoCm).ToList();
        }

        /// <summary>Comprimentos de todas as peças, do maior para o menor.</summary>
        public IEnumerable<int> Comprimentos => Pecas.Select(peca => peca.ComprimentoCm);

        /// <summary>Peças que cumprem o papel, da maior para a menor (vazio se a linha não tem esse papel).</summary>
        public IReadOnlyList<PecaDaLinha> ComPapel(PapelPeca papel) => Pecas.Where(peca => peca.Cumpre(papel)).ToList();

        /// <summary>
        /// Peças que podem ser colocadas entre os nós (D22): todas menos as desligadas na configuração (o inteiro sempre entra).
        /// É o que os geradores usam; a peça fixa do nó (54 do T) e a leitura de blocos existentes usam <see cref="Pecas"/>.
        /// </summary>
        /// <remarks>Calculada uma vez: a linha não muda depois de criada (os ajustes criam outra, em <see cref="ComAjustes"/>).</remarks>
        public IReadOnlyList<PecaDaLinha> PecasEntreOsNos
            => pecasEntreOsNos ??= Pecas.Where(peca => peca.Cumpre(PapelPeca.Inteiro) || CustoDasPecas.Da(peca).UsarEntreOsNos).ToList();

        private IReadOnlyList<PecaDaLinha>? pecasEntreOsNos;

        /// <summary>
        /// Peças que podem ser colocadas nas pontas soltas (trechos com extremidade livre): todas menos as desligadas na
        /// configuração para esse lugar (o inteiro sempre entra). Independente de <see cref="PecasEntreOsNos"/>.
        /// </summary>
        public IReadOnlyList<PecaDaLinha> PecasNasPontasSoltas
            => pecasNasPontasSoltas ??= Pecas.Where(peca => peca.Cumpre(PapelPeca.Inteiro) || CustoDasPecas.Da(peca).UsarNasPontasSoltas).ToList();

        private IReadOnlyList<PecaDaLinha>? pecasNasPontasSoltas;

        /// <summary>Peças permitidas num trecho conforme o tipo: com extremidade livre usa as pontas soltas; entre dois nós usa as de entre os nós.</summary>
        public IReadOnlyList<PecaDaLinha> PecasNoTrecho(bool temPontaLivre) => temPontaLivre ? PecasNasPontasSoltas : PecasEntreOsNos;

        /// <summary>Menor peça que pode ser colocada entre os nós (o menor passo que uma combinação de peças fecha).</summary>
        public int MenorComprimentoEntreOsNosCm => PecasEntreOsNos[^1].ComprimentoCm;

        /// <summary>Menor peça que pode ser colocada no trecho, conforme o tipo (com extremidade livre ou entre dois nós).</summary>
        public int MenorComprimentoNoTrecho(bool temPontaLivre) => PecasNoTrecho(temPontaLivre)[^1].ComprimentoCm;

        /// <summary>
        /// A mesma linha com todas as peças em uso (entre os nós e nas pontas soltas). Usada no fallback de trecho vazio:
        /// quando os blocos em uso não fecham o trecho, libera todos só para ele. Se já estão todos em uso, devolve ela mesma.
        /// </summary>
        public LinhaDeBlocos ComTodosOsBlocosEmUso()
            => PecasEntreOsNos.Count == Pecas.Count && PecasNasPontasSoltas.Count == Pecas.Count
                ? this
                : ComAjustes(CustoDasPecas.ComTodosEmUso(), Pesos, Limites);

        /// <summary>A peça em que as duas viram quando encostadas (D25), ou null se a linha não as funde.</summary>
        public PecaDaLinha? PecaFundida(int primeiroCm, int segundoCm)
        {
            foreach (var fusao in Fusoes)
                if (fusao.Junta(primeiroCm, segundoCm))
                    return PorComprimento(fusao.Resultado);
            return null;
        }

        public bool Tem(PapelPeca papel) => Pecas.Any(peca => peca.Cumpre(papel));

        /// <summary>Maior peça com o papel, ou null se a linha não tem esse papel.</summary>
        public PecaDaLinha? Principal(PapelPeca papel) => Pecas.FirstOrDefault(peca => peca.Cumpre(papel));

        public PecaDaLinha? PorComprimento(int comprimentoCm) => Pecas.FirstOrDefault(peca => peca.ComprimentoCm == comprimentoCm);

        /// <summary>A mesma linha com a tabela de peças, os pesos e os limites trocados (ajustes da configuração).</summary>
        public LinhaDeBlocos ComAjustes(TabelaDeCustoDasPecas custoDasPecas, PesosDaLinha pesos, LimitesDoGerador limites)
            => new(Id, Nome, EspessuraCm, ModuloCm, JuntaCm, Pecas, RegrasProprias, RegrasGeraisDesligadas)
            {
                CustoDasPecas = custoDasPecas,
                Pesos = pesos,
                Limites = limites,
                Fusoes = Fusoes,
            };

        public override string ToString() => $"Linha {Id} ({EspessuraCm} cm)";
    }
}
