using JFSForge.Core.PrimeiraFiada.Aberturas;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Linhas;

namespace JFSForge.Core.PrimeiraFiada.Modulacao
{
    /// <summary>
    /// Candidatos que acertam os batentes de portas e janelas (D17, etapa D). Soma-se ao <see cref="GeradorDeCandidatos"/>:
    /// as regras escolhem entre os dois.
    /// </summary>
    /// <remarks>
    /// O trecho é cortado nos batentes ("âncoras") em zonas de fora e zonas dentro do vão. Em cada âncora fica uma peça
    /// do batente (<see cref="OpcaoDeAncora"/>): uma peça inteira faceando, ou uma peça que atravessa deixando a sobra
    /// certa do lado de fora. Cada zona é preenchida pelo <see cref="PreenchedorDeZonas"/> (gerador e regras de sempre).
    /// Na zona de fora, a diferença vai para a junta ao lado da peça do batente se couber na faixa ideal; senão fica
    /// distribuída pelas juntas da zona. Dentro do vão a junta com a peça do batente fica em 1 cm e o ajuste fica entre os
    /// blocos de dentro. Um batente colado no nó (zona menor que meio bloco + junta) não vira âncora; um batente sem
    /// solução pode ser pulado (os outros continuam acertados).
    /// </remarks>
    public static class GeradorComVaos
    {
        /// <summary>Melhores caminhos guardados por opção de âncora na busca (feixe).</summary>
        private const int CaminhosPorOpcao = 4;

        /// <summary>Candidatos completos devolvidos às regras.</summary>
        private const int CandidatosDevolvidos = 12;

        /// <summary>Preenchimentos guardados por zona.</summary>
        private const int PreenchimentosPorZona = 2;

        /// <summary>Um batente que vira âncora: a posição e de que lado fica o lado de fora.</summary>
        private readonly record struct Ancora(double PosicaoCm, bool ForaAntes);

        /// <summary>
        /// Como a âncora é resolvida. Faceando: <see cref="Peca"/> inteira encostada no batente. Atravessando:
        /// <see cref="Peca"/> cruza o batente e deixa <see cref="SobraCm"/> do lado de fora.
        /// </summary>
        private sealed record OpcaoDeAncora(Ancora Ancora, PecaDaLinha Peca, bool Atravessa, double SobraCm, double CustoNoBatente)
        {
            /// <summary>Onde a peça da âncora começa e termina (cm no segmento).</summary>
            public (double inicio, double fim) Extensao()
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

        /// <summary>Zona da busca: o preenchimento e se ela fica do lado de fora (o ajuste vai para a junta do batente).</summary>
        private sealed record ZonaDoCaminho(ZonaPreenchida Zona, bool DeFora);

        /// <param name="PulouBatente">Desde a última âncora colocada algum batente ficou sem âncora: a zona atual contém um vão.</param>
        private sealed record Caminho(IReadOnlyList<OpcaoDeAncora> Opcoes, IReadOnlyList<ZonaDoCaminho> Zonas, double Custo, bool PulouBatente);

        public static IReadOnlyList<Candidato> Gerar(SegmentoDeModulacao segmento, ConfiguracaoPrimeiraFiada configuracao)
        {
            var ancoras = Ancoras(segmento);
            if (ancoras.Count == 0)
                return Array.Empty<Candidato>();

            // As zonas ficam entre âncoras: dentro delas, só o gerador do trecho inteiro.
            var preenchedor = new PreenchedorDeZonas(segmento, configuracao, acertarBatentes: false);
            var linha = segmento.Linha;
            var junta = linha.JuntaCm;

            IReadOnlyList<ZonaDoCaminho> Zonas(double inicio, double fim, bool ehOInicio, bool ehOFim, bool deFora)
            {
                // Dentro do vão a junta com a peça do batente fica fixa (1 cm); fora, ela pode receber o ajuste.
                var pontaInterna = PontaDaZona.JuntoDeUmaPeca(juntaAjustavel: deFora);
                var pontaInicio = ehOInicio ? PontaDaZona.DoInicioDo(segmento) : pontaInterna;
                var pontaFim = ehOFim ? PontaDaZona.DoFimDo(segmento) : pontaInterna;

                // Vãos só nas zonas de dentro (para as regras verem "dentro do vão"); na zona de fora o batente é a âncora.
                return preenchedor.Preencher(inicio, fim, pontaInicio, pontaFim, comVaos: !deFora, PreenchimentosPorZona)
                    .Select(zona => new ZonaDoCaminho(zona, deFora))
                    .ToList();
            }

            // Busca em feixe, da esquerda para a direita: cada caminho escolhe uma opção por âncora (ou pula o batente, quando
            // nenhuma opção cabe — ex.: porta a poucos cm de um canto) e preenche a zona antes dela.
            var caminhos = new List<Caminho> { new(Array.Empty<OpcaoDeAncora>(), Array.Empty<ZonaDoCaminho>(), 0, false) };

            foreach (var ancora in ancoras)
            {
                var proximos = new List<Caminho>();

                foreach (var opcao in OpcoesDaAncora(ancora, linha, segmento.AlgumaPontaLivre))
                {
                    var (inicioDaPeca, _) = opcao.Extensao();
                    var porEstaOpcao = new List<Caminho>();

                    foreach (var caminho in caminhos)
                    {
                        var comecoDaZona = caminho.Opcoes.Count == 0 ? 0 : caminho.Opcoes[^1].Extensao().fim + junta;
                        var deFora = ancora.ForaAntes && !caminho.PulouBatente;

                        foreach (var zona in Zonas(comecoDaZona, inicioDaPeca - junta, ehOInicio: caminho.Opcoes.Count == 0, ehOFim: false, deFora))
                        {
                            porEstaOpcao.Add(new Caminho(caminho.Opcoes.Append(opcao).ToList(), caminho.Zonas.Append(zona).ToList(),
                                                         caminho.Custo + zona.Zona.Custo + opcao.CustoNoBatente, false));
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
                var deFora = !ultima.Ancora.ForaAntes && !caminho.PulouBatente;

                foreach (var zona in Zonas(ultima.Extensao().fim + junta, segmento.ComprimentoCm, ehOInicio: false, ehOFim: true, deFora))
                    completos.Add(caminho with { Zonas = caminho.Zonas.Append(zona).ToList(), Custo = caminho.Custo + zona.Zona.Custo });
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
            var minimo = MedicaoDeBatentes.ZonaMinimaDeForaCm(linha);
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
        /// Peças que podem ficar na âncora: faceando, cada peça permitida faceando o batente; atravessando, cada sobra
        /// permitida deixada por um bloco inteiro que atravessa o batente (o que o recorte faz com um 39).
        /// </summary>
        private static IEnumerable<OpcaoDeAncora> OpcoesDaAncora(Ancora ancora, LinhaDeBlocos linha, bool temPontaLivre)
        {
            var tabela = linha.CustoDasPecas;
            var pecasDoTrecho = linha.PecasNoTrecho(temPontaLivre);
            foreach (var peca in pecasDoTrecho.Where(peca => tabela.Da(peca).NoBatente != null))
                yield return new OpcaoDeAncora(ancora, peca, Atravessa: false, peca.ComprimentoCm, tabela.Da(peca).NoBatente!.Value);

            foreach (var sobra in pecasDoTrecho.Where(peca => tabela.Da(peca).SobraNoBatente != null))
            foreach (var queAtravessa in linha.Pecas.Where(peca => peca.Cumpre(PapelPeca.Inteiro) && peca.ComprimentoCm > sobra.ComprimentoCm + linha.JuntaCm))
                yield return new OpcaoDeAncora(ancora, queAtravessa, Atravessa: true, sobra.ComprimentoCm, tabela.Da(sobra).SobraNoBatente!.Value);
        }

        /// <summary>Zonas e peças das âncoras, em ordem, num candidato do segmento inteiro.</summary>
        private static Candidato Montar(SegmentoDeModulacao segmento, Caminho caminho, ConfiguracaoPrimeiraFiada configuracao)
        {
            var itens = new List<ItemDoSegmento>();

            for (var indice = 0; indice < caminho.Zonas.Count; indice++)
            {
                itens.Add(ItemDoSegmento.DeZona(AjusteNaJuntaDoBatente(caminho, indice, segmento.Linha.JuntaCm, configuracao)));
                if (indice < caminho.Opcoes.Count)
                    itens.Add(ItemDoSegmento.DePeca(caminho.Opcoes[indice].Peca));
            }

            return PreenchedorDeZonas.Montar(segmento, itens);
        }

        /// <summary>
        /// Zona de fora com juntas variáveis: se o ajuste todo couber na junta ao lado da peça do batente (faixa ideal), fica
        /// só nela; senão continua distribuído pelas juntas da zona (D17).
        /// </summary>
        private static ZonaPreenchida AjusteNaJuntaDoBatente(Caminho caminho, int indiceDaZona, double junta, ConfiguracaoPrimeiraFiada configuracao)
        {
            var (zona, deFora) = (caminho.Zonas[indiceDaZona].Zona, caminho.Zonas[indiceDaZona].DeFora);
            var ajuste = zona.AjusteTotalCm(junta);

            if (!deFora || zona.Vazia || Math.Abs(ajuste) < 1e-9 || !configuracao.ForaDoModulo.JuntaNaFaixaIdeal(junta + ajuste))
                return zona;

            // A âncora depois da zona tem o lado de fora nesta zona? Então a junta do fim; senão a do início.
            var temAncoraDepois = indiceDaZona < caminho.Opcoes.Count;
            var naPontaDoFim = temAncoraDepois && caminho.Opcoes[indiceDaZona].Ancora.ForaAntes;
            return zona.ComAjusteSoNaPonta(naPontaDoFim, junta);
        }
    }
}
