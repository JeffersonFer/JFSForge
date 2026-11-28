using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using JFSForge.Core.PrimeiraFiada.Aberturas;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Regras;

namespace JFSForge.Core.PrimeiraFiada.Modulacao
{
    /// <summary>
    /// Candidatos que acertam os batentes de portas e janelas (D17, etapa D). Soma-se ao <see cref="GeradorDeCandidatos"/>:
    /// as regras escolhem entre os dois.
    /// </summary>
    /// <remarks>
    /// O trecho é cortado nos batentes ("âncoras") em zonas de fora e zonas dentro do vão. Em cada âncora fica uma peça
    /// do batente (<see cref="OpcaoDeAncora"/>): uma peça inteira faceando, ou uma peça que atravessa deixando a sobra
    /// certa do lado de fora. Cada zona é preenchida pelo gerador e pelas regras de sempre, como um segmento pequeno.
    /// Na zona de fora, a diferença vai para a junta ao lado da peça do batente se couber na faixa ideal; senão fica
    /// distribuída pelas juntas da zona. Dentro do vão vale tudo (as regras puxam os compensadores para lá).
    /// Um batente colado no nó (zona menor que meio bloco + junta) não vira âncora.
    /// </remarks>
    public static class GeradorComVaos
    {
        /// <summary>Melhores caminhos guardados por opção de âncora na busca (feixe).</summary>
        private const int CaminhosPorOpcao = 4;

        /// <summary>Candidatos completos devolvidos às regras.</summary>
        private const int CandidatosDevolvidos = 12;

        /// <summary>Um batente que vira âncora: a posição e de que lado fica o lado de fora.</summary>
        private readonly record struct Ancora(double PosicaoCm, bool ForaAntes);

        /// <summary>
        /// Como a âncora é resolvida. Faceando: <see cref="Peca"/> inteira encostada no batente. Atravessando:
        /// <see cref="Peca"/> cruza o batente e deixa <see cref="SobraCm"/> do lado de fora.
        /// </summary>
        private sealed record OpcaoDeAncora(Ancora Ancora, PecaDaLinha Peca, bool Atravessa, double SobraCm, double CustoNoBatente)
        {
            /// <summary>Onde a peça da âncora começa e termina (cm no segmento).</summary>
            public (double inicio, double fim) Extensao(double junta)
            {
                if (Ancora.ForaAntes)
                {
                    var inicio = Atravessa ? Ancora.PosicaoCm - SobraCm : Ancora.PosicaoCm - Peca.ComprimentoCm;
                    return (inicio, inicio + Peca.ComprimentoCm);
                }

                var fim = Atravessa ? Ancora.PosicaoCm + SobraCm : Ancora.PosicaoCm + Peca.ComprimentoCm;
                return (fim - Peca.ComprimentoCm, fim);
            }
        }

        /// <summary>Zona preenchida: o candidato do segmento pequeno e o custo dele pelas regras.</summary>
        private sealed record ZonaPreenchida(Candidato Candidato, double Custo, bool DeFora);

        /// <param name="PulouBatente">Desde a última âncora colocada algum batente ficou sem âncora: a zona atual contém um vão.</param>
        private sealed record Caminho(IReadOnlyList<OpcaoDeAncora> Opcoes, IReadOnlyList<ZonaPreenchida> Zonas, double Custo, bool PulouBatente);

        /// <summary>
        /// Já dentro de uma geração com vãos: as zonas são preenchidas só pelo gerador do trecho inteiro (evita que a zona
        /// que contém um batente pulado gere zonas de novo, sem fim).
        /// </summary>
        [ThreadStatic] private static int profundidade;

        /// <summary>
        /// Zonas já preenchidas, por configuração: a otimização de quem passa remonta os mesmos trechos muitas vezes e as
        /// zonas se repetem. Como o <see cref="CacheDeModulacao"/>, supõe que a configuração não muda depois de usada.
        /// </summary>
        private static readonly ConditionalWeakTable<ConfiguracaoPrimeiraFiada, ConcurrentDictionary<string, IReadOnlyList<ZonaPreenchida>>> ZonasPorConfiguracao = new();

        public static IReadOnlyList<Candidato> Gerar(SegmentoDeModulacao segmento, ConfiguracaoPrimeiraFiada configuracao)
        {
            if (profundidade > 0)
                return Array.Empty<Candidato>();

            var ancoras = Ancoras(segmento);
            if (ancoras.Count == 0)
                return Array.Empty<Candidato>();

            profundidade++;
            try
            {
                return Buscar(segmento, configuracao, ancoras);
            }
            finally
            {
                profundidade--;
            }
        }

        private static IReadOnlyList<Candidato> Buscar(SegmentoDeModulacao segmento, ConfiguracaoPrimeiraFiada configuracao, List<Ancora> ancoras)
        {
            var linha = segmento.Linha;
            var junta = linha.JuntaCm;
            var zonasJaAvaliadas = ZonasPorConfiguracao.GetValue(configuracao, _ => new ConcurrentDictionary<string, IReadOnlyList<ZonaPreenchida>>());

            // Busca em feixe, da esquerda para a direita: cada caminho escolhe uma opção por âncora (ou pula o batente, quando
            // nenhuma opção cabe — ex.: porta a poucos cm de um canto) e preenche a zona antes dela.
            var caminhos = new List<Caminho> { new(Array.Empty<OpcaoDeAncora>(), Array.Empty<ZonaPreenchida>(), 0, false) };

            foreach (var ancora in ancoras)
            {
                var proximos = new List<Caminho>();

                foreach (var opcao in OpcoesDaAncora(ancora, linha, configuracao))
                {
                    var (inicioDaPeca, _) = opcao.Extensao(junta);
                    var porEstaOpcao = new List<Caminho>();

                    foreach (var caminho in caminhos)
                    {
                        var comecoDaZona = caminho.Opcoes.Count == 0 ? 0 : caminho.Opcoes[^1].Extensao(junta).fim + junta;
                        var zonaDeFora = ancora.ForaAntes && !caminho.PulouBatente;

                        foreach (var zona in Preencher(segmento, configuracao, comecoDaZona, inicioDaPeca - junta,
                                                       ehOInicio: caminho.Opcoes.Count == 0, ehOFim: false, zonaDeFora, zonasJaAvaliadas))
                        {
                            porEstaOpcao.Add(new Caminho(caminho.Opcoes.Append(opcao).ToList(), caminho.Zonas.Append(zona).ToList(),
                                                         caminho.Custo + zona.Custo + opcao.CustoNoBatente, false));
                        }
                    }

                    proximos.AddRange(porEstaOpcao.OrderBy(caminho => caminho.Custo).Take(CaminhosPorOpcao));
                }

                // Pular este batente: a zona segue até a próxima âncora (as regras cobram o batente fora da regra).
                proximos.AddRange(caminhos.Select(caminho => caminho with { PulouBatente = true }).OrderBy(caminho => caminho.Custo).Take(CaminhosPorOpcao));

                caminhos = proximos;
            }

            // Última zona: da última âncora colocada até o fim do segmento.
            var completos = new List<Caminho>();
            foreach (var caminho in caminhos.Where(caminho => caminho.Opcoes.Count > 0))
            {
                var ultima = caminho.Opcoes[^1];
                var comecoDaZona = ultima.Extensao(junta).fim + junta;
                var zonaDeFora = !ultima.Ancora.ForaAntes && !caminho.PulouBatente;

                foreach (var zona in Preencher(segmento, configuracao, comecoDaZona, segmento.ComprimentoCm,
                                               ehOInicio: false, ehOFim: true, zonaDeFora, zonasJaAvaliadas))
                    completos.Add(caminho with { Zonas = caminho.Zonas.Append(zona).ToList(), Custo = caminho.Custo + zona.Custo });
            }

            return completos
                .OrderBy(caminho => caminho.Custo)
                .Take(CandidatosDevolvidos)
                .Select(caminho => Montar(segmento, caminho, configuracao))
                .ToList();
        }

        /// <summary>Batentes que viram âncora, em ordem: dentro do segmento e com a zona de fora de pelo menos meio bloco + junta.</summary>
        private static List<Ancora> Ancoras(SegmentoDeModulacao segmento)
        {
            var linha = segmento.Linha;
            var minimo = (linha.Principal(PapelPeca.Meio)?.ComprimentoCm ?? 0) + linha.JuntaCm;
            var ancoras = new List<Ancora>();

            foreach (var vao in segmento.Vaos.OrderBy(vao => vao.InicioCm))
            {
                var foraAntes = ancoras.Count == 0 ? vao.InicioCm : vao.InicioCm - ancoras[^1].PosicaoCm;
                if (vao.InicioCm > linha.JuntaCm && foraAntes >= minimo)
                    ancoras.Add(new Ancora(vao.InicioCm, ForaAntes: true));

                if (vao.FimCm < segmento.ComprimentoCm - linha.JuntaCm && segmento.ComprimentoCm - vao.FimCm >= minimo)
                    ancoras.Add(new Ancora(vao.FimCm, ForaAntes: false));
            }

            // Vãos sobrepostos ou colados demais: fica só o que dá para alternar fora/dentro.
            return ancoras.Where((ancora, indice) => indice == 0 || ancora.ForaAntes != ancoras[indice - 1].ForaAntes).ToList();
        }

        /// <summary>
        /// Peças que podem ficar na âncora: faceando, cada peça permitida no batente; atravessando, cada sobra permitida
        /// (19, 34) deixada por um bloco inteiro que atravessa o batente (o que o recorte faz com um 39).
        /// </summary>
        private static IEnumerable<OpcaoDeAncora> OpcoesDaAncora(Ancora ancora, LinhaDeBlocos linha, ConfiguracaoPrimeiraFiada configuracao)
        {
            var tabela = linha.CustoDasPecas;
            foreach (var peca in linha.Pecas.Where(peca => tabela.Da(peca).NoBatente != null))
                yield return new OpcaoDeAncora(ancora, peca, Atravessa: false, peca.ComprimentoCm, tabela.Da(peca).NoBatente!.Value);

            foreach (var sobra in linha.Pecas.Where(peca => tabela.Da(peca).SobraNoBatente != null))
            foreach (var queAtravessa in linha.Pecas.Where(peca => peca.Cumpre(PapelPeca.Inteiro) && peca.ComprimentoCm > sobra.ComprimentoCm + linha.JuntaCm))
                yield return new OpcaoDeAncora(ancora, queAtravessa, Atravessa: true, sobra.ComprimentoCm, tabela.Da(sobra).SobraNoBatente!.Value);
        }

        /// <summary>
        /// Preenche a zona [início, fim] como um segmento pequeno (as juntas com as peças vizinhas já descontadas) e devolve
        /// os melhores preenchimentos pelas regras. Zona vazia (as peças vizinhas a uma junta uma da outra) também vale.
        /// </summary>
        private static IReadOnlyList<ZonaPreenchida> Preencher(SegmentoDeModulacao segmento, ConfiguracaoPrimeiraFiada configuracao,
                                                               double inicioCm, double fimCm, bool ehOInicio, bool ehOFim, bool zonaDeFora,
                                                               ConcurrentDictionary<string, IReadOnlyList<ZonaPreenchida>> zonasJaAvaliadas)
        {
            var junta = segmento.Linha.JuntaCm;
            var comprimento = fimCm - inicioCm;

            // Dentro do vão a junta com a peça do batente fica fixa (1 cm); fora, ela pode receber o ajuste.
            var pontaInterna = zonaDeFora ? TipoDePonta.Encontro : TipoDePonta.Batente;
            var pontaInicio = ehOInicio ? segmento.PontaInicio : pontaInterna;
            var pontaFim = ehOFim ? segmento.PontaFim : pontaInterna;
            var noDoInicio = ehOInicio ? segmento.NoDoInicio : null;
            var noDoFim = ehOFim ? segmento.NoDoFim : null;

            // Vãos só nas zonas de dentro (para as regras verem "dentro do vão"); na zona de fora o batente é a âncora.
            IReadOnlyList<VaoNoSegmento> vaos = zonaDeFora
                ? Array.Empty<VaoNoSegmento>()
                : segmento.Vaos.Select(vao => new VaoNoSegmento(vao.AberturaId, vao.Tipo, vao.InicioCm - inicioCm, vao.FimCm - inicioCm,
                                                                vao.BaseCm, vao.TopoCm, vao.CortaAFiada, vao.PuxaCompensadores)).ToList();

            var chave = $"{segmento.Linha.Id}|{comprimento:F3}|{pontaInicio}|{pontaFim}|{noDoInicio}|{noDoFim}|{segmento.NumeroDaFiada}|{string.Join(",", vaos.Select(vao => vao.Chave))}";
            if (zonasJaAvaliadas.TryGetValue(chave, out var guardadas))
                return guardadas;

            IReadOnlyList<ZonaPreenchida> resultado;

            if (comprimento < -junta - 1e-6)
            {
                resultado = Array.Empty<ZonaPreenchida>();
            }
            else if (comprimento < segmento.Linha.Pecas.Min(peca => peca.ComprimentoCm))
            {
                // Sem peça: as duas vizinhas ficam a (comprimento + 2 juntas) uma da outra; só serve se isso for uma junta aceitável
                // (ou se ficar dentro de um vão que some no recorte).
                var juntaUnica = comprimento + 2 * junta;
                var aceitavel = configuracao.ForaDoModulo.JuntaAceita(juntaUnica) || (!zonaDeFora && segmento.Vaos.Any(vao => vao.CortaAFiada));
                resultado = aceitavel && !ehOInicio && !ehOFim
                    ? new[] { new ZonaPreenchida(new Candidato(new SegmentoDeModulacao(segmento.Linha, 0, pontaInicio, pontaFim), Array.Empty<PecaDaLinha>(),
                                                                acrescimoPorJuntaCm: comprimento), 0, zonaDeFora) }
                    : Array.Empty<ZonaPreenchida>();
            }
            else
            {
                var subSegmento = new SegmentoDeModulacao(segmento.Linha, comprimento, pontaInicio, pontaFim, $"{segmento.Descricao} (zona)",
                                                          noDoInicio, noDoFim, vaos, segmento.NumeroDaFiada);
                var modulacao = AvaliadorDeModulacao.Modular(subSegmento, configuracao);
                resultado = modulacao.Melhores
                    .Where(avaliado => avaliado.Candidato.FolgaTotalCm < 1e-6)
                    .Take(2)
                    .Select(avaliado => new ZonaPreenchida(avaliado.Candidato, avaliado.CustoTotal, zonaDeFora))
                    .ToList();
            }

            zonasJaAvaliadas[chave] = resultado;
            return resultado;
        }

        /// <summary>Junta as zonas e as peças das âncoras num candidato do segmento inteiro, com a largura de cada junta.</summary>
        private static Candidato Montar(SegmentoDeModulacao segmento, Caminho caminho, ConfiguracaoPrimeiraFiada configuracao)
        {
            var junta = segmento.Linha.JuntaCm;
            var pecas = new List<PecaDaLinha>();
            var larguras = new List<double>();
            var acrescimoNoInicio = 0.0;
            var acrescimoNoFim = 0.0;

            // Junta pendente entre a última peça colocada e a próxima.
            double? juntaPendente = null;

            void Colocar(PecaDaLinha peca)
            {
                if (pecas.Count > 0)
                    larguras.Add(juntaPendente ?? junta);
                pecas.Add(peca);
                juntaPendente = null;
            }

            for (var indice = 0; indice < caminho.Zonas.Count; indice++)
            {
                var zona = caminho.Zonas[indice];
                var candidatoDaZona = zona.DeFora ? ConcentrarNaJuntaDoBatente(zona.Candidato, caminho, indice, configuracao) : zona.Candidato;
                var ehAPrimeira = indice == 0;
                var ehAUltima = indice == caminho.Zonas.Count - 1;

                if (candidatoDaZona.Pecas.Count == 0)
                {
                    // Zona vazia (comprimento guardado no acréscimo): uma junta só entre a peça da âncora anterior e a da próxima.
                    juntaPendente = candidatoDaZona.AcrescimoPorJuntaCm + 2 * junta;
                }
                else
                {
                    if (ehAPrimeira)
                        acrescimoNoInicio = candidatoDaZona.AcrescimoNaPontaDoInicioCm;
                    else
                        juntaPendente = junta + candidatoDaZona.AcrescimoNaPontaDoInicioCm;

                    for (var pecaDaZona = 0; pecaDaZona < candidatoDaZona.Pecas.Count; pecaDaZona++)
                    {
                        if (pecaDaZona > 0)
                            juntaPendente = candidatoDaZona.LarguraDasJuntas[pecaDaZona - 1];
                        Colocar(candidatoDaZona.Pecas[pecaDaZona]);
                    }

                    if (ehAUltima)
                        acrescimoNoFim = candidatoDaZona.AcrescimoNaPontaDoFimCm;
                    else
                        juntaPendente = junta + candidatoDaZona.AcrescimoNaPontaDoFimCm;
                }

                if (!ehAUltima)
                    Colocar(caminho.Opcoes[indice].Peca);
            }

            return Candidato.ComJuntas(segmento, pecas, larguras, acrescimoNoInicio, acrescimoNoFim);
        }

        /// <summary>
        /// Zona de fora com juntas variáveis: se a diferença toda couber na junta ao lado da peça do batente (faixa ideal),
        /// fica só nela; senão continua distribuída pelas juntas da zona (D17).
        /// </summary>
        private static Candidato ConcentrarNaJuntaDoBatente(Candidato zona, Caminho caminho, int indiceDaZona, ConfiguracaoPrimeiraFiada configuracao)
        {
            if (!zona.TemJuntasVariaveis || zona.Pecas.Count == 0)
                return zona;

            var junta = zona.Segmento.Linha.JuntaCm;
            var diferenca = zona.LarguraDasJuntas.Sum(largura => largura - junta) + zona.AcrescimoNaPontaDoInicioCm + zona.AcrescimoNaPontaDoFimCm;
            if (!configuracao.ForaDoModulo.JuntaNaFaixaIdeal(junta + diferenca))
                return zona;

            // A âncora depois da zona tem o batente do lado desta zona? Então a junta do fim; senão a do início.
            var temAncoraDepois = indiceDaZona < caminho.Opcoes.Count;
            var juntaDoFim = temAncoraDepois && caminho.Opcoes[indiceDaZona].Ancora.ForaAntes;
            var juntasNominais = Enumerable.Repeat((double)junta, zona.LarguraDasJuntas.Count).ToList();

            return juntaDoFim
                ? Candidato.ComJuntas(zona.Segmento, zona.Pecas, juntasNominais, 0, diferenca)
                : Candidato.ComJuntas(zona.Segmento, zona.Pecas, juntasNominais, diferenca, 0);
        }
    }
}
