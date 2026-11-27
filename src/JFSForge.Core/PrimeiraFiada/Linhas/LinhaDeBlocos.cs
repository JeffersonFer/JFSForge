namespace JFSForge.Core.PrimeiraFiada.Linhas
{
    /// <summary>
    /// Uma linha (família) de blocos: espessura, módulo, junta e as peças disponíveis (a altura da fiada fica na configuração).
    /// Cada linha é declarada num arquivo próprio (ex.: <see cref="Linha14"/>) e registrada em <see cref="RegistroDeLinhas"/> (D14).
    /// </summary>
    /// <remarks>
    /// Todas as medidas em centímetros. Os comprimentos das peças são nominais (sem a junta).
    /// </remarks>
    public sealed class LinhaDeBlocos
    {
        /// <summary>Identificador estável usado em configurações gravadas (ex.: "14"). Não mudar depois de publicado.</summary>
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
            };

        public override string ToString() => $"Linha {Id} ({EspessuraCm} cm)";
    }
}
