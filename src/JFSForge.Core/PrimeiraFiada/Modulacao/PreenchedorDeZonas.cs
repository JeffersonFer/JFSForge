using JFSForge.Core.PrimeiraFiada.Aberturas;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Nos;

namespace JFSForge.Core.PrimeiraFiada.Modulacao
{
    /// <summary>
    /// Ponta de uma zona. Na ponta do segmento vale a do segmento (canto, encontro, livre…); entre uma zona e uma peça já
    /// colocada a junta com a peça está descontada e pode variar (<see cref="TipoDePonta.Encontro"/>) ou fica fixa em 1 cm
    /// (<see cref="TipoDePonta.Batente"/>).
    /// </summary>
    public readonly record struct PontaDaZona(TipoDePonta Tipo, TipoDeNo? No, bool Interna)
    {
        public static PontaDaZona DoInicioDo(SegmentoDeModulacao segmento) => new(segmento.PontaInicio, segmento.NoDoInicio, false);

        public static PontaDaZona DoFimDo(SegmentoDeModulacao segmento) => new(segmento.PontaFim, segmento.NoDoFim, false);

        /// <summary>Encostada numa peça já colocada: a junta com ela pode receber ajuste (true) ou fica em 1 cm (false).</summary>
        public static PontaDaZona JuntoDeUmaPeca(bool juntaAjustavel)
            => new(juntaAjustavel ? TipoDePonta.Encontro : TipoDePonta.Batente, null, true);
    }

    /// <summary>
    /// Um pedaço de segmento preenchido por conta própria: as peças, a largura das juntas entre elas e quanto as juntas das
    /// pontas têm a mais que a nominal. Zona vazia: nenhuma peça, só a distância entre as vizinhas.
    /// </summary>
    public sealed class ZonaPreenchida
    {
        public IReadOnlyList<PecaDaLinha> Pecas { get; }
        public IReadOnlyList<double> LarguraDasJuntas { get; }
        public double AcrescimoNoInicioCm { get; }
        public double AcrescimoNoFimCm { get; }

        /// <summary>Custo da zona pelas regras (como um segmento pequeno).</summary>
        public double Custo { get; }

        /// <summary>Zona vazia (só entre duas peças): a distância entre a peça de antes e a de depois, uma junta só.</summary>
        public double DistanciaSemPecaCm { get; }

        public bool Vazia => Pecas.Count == 0;

        private ZonaPreenchida(IReadOnlyList<PecaDaLinha> pecas, IReadOnlyList<double> larguraDasJuntas, double acrescimoNoInicioCm,
                               double acrescimoNoFimCm, double custo, double distanciaSemPecaCm)
        {
            Pecas = pecas;
            LarguraDasJuntas = larguraDasJuntas;
            AcrescimoNoInicioCm = acrescimoNoInicioCm;
            AcrescimoNoFimCm = acrescimoNoFimCm;
            Custo = custo;
            DistanciaSemPecaCm = distanciaSemPecaCm;
        }

        public static ZonaPreenchida De(Candidato candidato, double custo)
            => new(candidato.Pecas, candidato.LarguraDasJuntas, candidato.AcrescimoNaPontaDoInicioCm, candidato.AcrescimoNaPontaDoFimCm, custo, 0);

        public static ZonaPreenchida SemPeca(double distanciaCm)
            => new(Array.Empty<PecaDaLinha>(), Array.Empty<double>(), 0, 0, 0, distanciaCm);

        /// <summary>
        /// A mesma zona com todo o ajuste numa ponta só (as outras juntas na nominal). D17: na zona de fora, a junta ao lado
        /// da peça do batente leva o ajuste.
        /// </summary>
        public ZonaPreenchida ComAjusteSoNaPonta(bool naPontaDoFim, double juntaNominal)
        {
            var ajuste = AjusteTotalCm(juntaNominal);
            var nominais = Enumerable.Repeat(juntaNominal, LarguraDasJuntas.Count).ToList();
            return naPontaDoFim
                ? new ZonaPreenchida(Pecas, nominais, 0, ajuste, Custo, 0)
                : new ZonaPreenchida(Pecas, nominais, ajuste, 0, Custo, 0);
        }

        /// <summary>Soma do que as juntas da zona têm a mais (ou a menos) que a nominal.</summary>
        public double AjusteTotalCm(double juntaNominal)
            => LarguraDasJuntas.Sum(largura => largura - juntaNominal) + AcrescimoNoInicioCm + AcrescimoNoFimCm;
    }

    /// <summary>Um item de um segmento montado em partes: uma zona preenchida ou uma peça já decidida.</summary>
    public readonly record struct ItemDoSegmento(ZonaPreenchida? Zona, PecaDaLinha? Peca)
    {
        public static ItemDoSegmento DeZona(ZonaPreenchida zona) => new(zona, null);

        public static ItemDoSegmento DePeca(PecaDaLinha peca) => new(null, peca);
    }

    /// <summary>
    /// Preenche pedaços de um segmento como segmentos pequenos, com o gerador e as regras de sempre, e monta o segmento
    /// inteiro a partir das zonas e das peças já decididas. Usado pelo gerador das aberturas (D17) e pela 2ª fiada
    /// defasada (D18). Cada instância guarda as zonas já preenchidas (vale para um segmento e uma configuração).
    /// </summary>
    public sealed class PreenchedorDeZonas
    {
        private readonly SegmentoDeModulacao segmento;
        private readonly ConfiguracaoPrimeiraFiada configuracao;
        private readonly bool acertarBatentes;
        private readonly CacheDeModulacao? cache;
        private readonly Dictionary<string, IReadOnlyList<ZonaPreenchida>> jaPreenchidas = new();

        /// <param name="acertarBatentes">
        /// As zonas com vão usam também o gerador das aberturas. Falso dentro do próprio gerador das aberturas (as zonas
        /// dele já estão entre âncoras).
        /// </param>
        /// <param name="cache">Cache do planejamento: zonas iguais de trechos diferentes são preenchidas uma vez só.</param>
        public PreenchedorDeZonas(SegmentoDeModulacao segmento, ConfiguracaoPrimeiraFiada configuracao, bool acertarBatentes, CacheDeModulacao? cache = null)
        {
            this.cache = cache;
            this.segmento = segmento;
            this.configuracao = configuracao;
            this.acertarBatentes = acertarBatentes;
        }

        /// <summary>
        /// Os melhores preenchimentos de [início, fim] (cm no segmento), do mais barato para o mais caro. Vazio se nada
        /// serve. <paramref name="comVaos"/>: a zona enxerga os vãos do segmento (para as regras de "dentro do vão").
        /// </summary>
        public IReadOnlyList<ZonaPreenchida> Preencher(double inicioCm, double fimCm, PontaDaZona inicio, PontaDaZona fim, bool comVaos, int quantas)
        {
            var junta = segmento.Linha.JuntaCm;
            var comprimento = fimCm - inicioCm;

            IReadOnlyList<VaoNoSegmento> vaos = comVaos
                ? segmento.Vaos.Select(vao => new VaoNoSegmento(vao.AberturaId, vao.Tipo, vao.InicioCm - inicioCm, vao.FimCm - inicioCm,
                                                                vao.BaseCm, vao.TopoCm, vao.CortaAFiada, vao.PuxaCompensadores)).ToList()
                : Array.Empty<VaoNoSegmento>();

            var chave = $"{comprimento:F3}|{inicio}|{fim}|{quantas}|{string.Join(",", vaos.Select(vao => vao.Chave))}";
            if (jaPreenchidas.TryGetValue(chave, out var guardadas))
                return guardadas;

            var resultado = comprimento < segmento.Linha.MenorComprimentoNoTrecho(segmento.AlgumaPontaLivre)
                ? SemPeca(comprimento, inicio, fim, comVaos)
                : ComPecas(comprimento, inicio, fim, vaos, quantas);

            jaPreenchidas[chave] = resultado;
            return resultado;

            IReadOnlyList<ZonaPreenchida> SemPeca(double comprimentoDaZona, PontaDaZona pontaInicio, PontaDaZona pontaFim, bool zonaComVaos)
            {
                // Entre duas peças: elas ficam a (comprimento + 2 juntas) uma da outra, e isso precisa ser uma junta aceitável
                // (ou ficar dentro de um vão que some no recorte).
                if (pontaInicio.Interna && pontaFim.Interna)
                {
                    var distancia = comprimentoDaZona + 2 * junta;
                    var aceitavel = comprimentoDaZona >= -junta - 1e-6
                        && (configuracao.ForaDoModulo.JuntaAceita(distancia) || (zonaComVaos && segmento.Vaos.Any(vao => vao.CortaAFiada)));
                    return aceitavel ? new[] { ZonaPreenchida.SemPeca(distancia) } : Array.Empty<ZonaPreenchida>();
                }

                // Na ponta do segmento a zona precisa de pelo menos uma peça (quem monta não cria zona onde a peça já encosta na ponta).
                return Array.Empty<ZonaPreenchida>();
            }
        }

        private IReadOnlyList<ZonaPreenchida> ComPecas(double comprimento, PontaDaZona inicio, PontaDaZona fim, IReadOnlyList<VaoNoSegmento> vaos, int quantas)
        {
            var subSegmento = new SegmentoDeModulacao(segmento.Linha, comprimento, inicio.Tipo, fim.Tipo, $"{segmento.Descricao} (zona)",
                                                      inicio.No, fim.No, vaos, segmento.NumeroDaFiada);
            var modulacao = cache?.ModularZona(subSegmento, acertarBatentes) ?? AvaliadorDeModulacao.Modular(subSegmento, configuracao, acertarBatentes);
            return modulacao
                .Melhores
                .Where(avaliado => avaliado.Candidato.FolgaTotalCm < 1e-6)
                .Take(quantas)
                .Select(avaliado => ZonaPreenchida.De(avaliado.Candidato, avaliado.CustoTotal))
                .ToList();
        }

        /// <summary>Junta as zonas e as peças decididas, em ordem, num candidato do segmento inteiro (largura de cada junta).</summary>
        public static Candidato Montar(SegmentoDeModulacao segmento, IReadOnlyList<ItemDoSegmento> itens)
        {
            var junta = segmento.Linha.JuntaCm;
            var pecas = new List<PecaDaLinha>();
            var larguras = new List<double>();
            var acrescimoNoInicio = 0.0;
            var acrescimoNoFim = 0.0;
            double? juntaPendente = null;

            void Colocar(PecaDaLinha peca)
            {
                if (pecas.Count > 0)
                    larguras.Add(juntaPendente ?? junta);
                pecas.Add(peca);
                juntaPendente = null;
            }

            for (var indice = 0; indice < itens.Count; indice++)
            {
                var ehOPrimeiro = indice == 0;
                var ehOUltimo = indice == itens.Count - 1;

                if (itens[indice].Peca is { } peca)
                {
                    Colocar(peca);
                    continue;
                }

                var zona = itens[indice].Zona!;

                if (zona.Vazia)
                {
                    juntaPendente = zona.DistanciaSemPecaCm;
                    continue;
                }

                if (ehOPrimeiro)
                    acrescimoNoInicio = zona.AcrescimoNoInicioCm;
                else
                    juntaPendente = junta + zona.AcrescimoNoInicioCm;

                for (var pecaDaZona = 0; pecaDaZona < zona.Pecas.Count; pecaDaZona++)
                {
                    if (pecaDaZona > 0)
                        juntaPendente = zona.LarguraDasJuntas[pecaDaZona - 1];
                    Colocar(zona.Pecas[pecaDaZona]);
                }

                if (ehOUltimo)
                    acrescimoNoFim = zona.AcrescimoNoFimCm;
                else
                    juntaPendente = junta + zona.AcrescimoNoFimCm;
            }

            return Candidato.ComJuntas(segmento, pecas, larguras, acrescimoNoInicio, acrescimoNoFim);
        }
    }
}
