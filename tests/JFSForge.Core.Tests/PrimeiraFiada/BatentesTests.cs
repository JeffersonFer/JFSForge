using JFSForge.Core.PrimeiraFiada.Aberturas;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using JFSForge.Core.PrimeiraFiada.Nos;
using JFSForge.Core.PrimeiraFiada.Regras;
using Xunit;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>D17, etapa B: aberturas chegam ao segmento e o PosicaoNoTrecho mede cada batente.</summary>
    public class BatentesTests
    {
        private static readonly LinhaDeBlocos BlocosDe14 = RegistroDeLinhas.PorId(Linha14x39.Id)!;

        private static Candidato SoInteiros(double comprimento, params VaoNoSegmento[] vaos)
        {
            var segmento = new SegmentoDeModulacao(BlocosDe14, comprimento, TipoDePonta.Encontro, TipoDePonta.Encontro, "teste", vaos: vaos);
            var inteiro = BlocosDe14.Principal(PapelPeca.Inteiro)!;
            var quantidade = (int)Math.Round((comprimento + BlocosDe14.JuntaCm) / (inteiro.ComprimentoCm + BlocosDe14.JuntaCm));
            return new Candidato(segmento, Enumerable.Repeat(inteiro, quantidade).ToList());
        }

        private static VaoNoSegmento Porta(double inicio, double fim) => new("p", TipoDeAbertura.Porta, inicio, fim, 0, 210, cortaAFiada: true);

        [Fact]
        public void BlocosAtravessandoOsDoisBatentes_SobraMedidaPeloLadoDeFora()
        {
            // 39 a cada 40 cm: peças em 80–119 e 160–199 cruzam os batentes 100 e 190.
            var batentes = PosicaoNoTrecho.Batentes(SoInteiros(279, Porta(100, 190)));

            var doInicio = batentes.Single(batente => batente.LadoDoInicioDoVao);
            Assert.Equal(EncontroComOBatente.Atravessando, doInicio.Encontro);
            Assert.Equal(2, doInicio.IndiceDaPeca);
            Assert.Equal(20, doInicio.SobraForaCm, 6);

            var doFim = batentes.Single(batente => !batente.LadoDoInicioDoVao);
            Assert.Equal(EncontroComOBatente.Atravessando, doFim.Encontro);
            Assert.Equal(4, doFim.IndiceDaPeca);
            Assert.Equal(9, doFim.SobraForaCm, 6);
            Assert.Equal(89, doFim.ZonaDeForaCm, 6);
        }

        [Fact]
        public void JuntaNoBatente_PecaFaceando()
        {
            // Batente em 79: a peça 40–79 termina nele (o bloco de dentro começa em 80, a uma junta).
            var doInicio = PosicaoNoTrecho.Batentes(SoInteiros(279, Porta(79, 160))).Single(batente => batente.LadoDoInicioDoVao);

            Assert.Equal(EncontroComOBatente.Faceando, doInicio.Encontro);
            Assert.Equal(1, doInicio.IndiceDaPeca);
            Assert.Equal(39, doInicio.SobraForaCm, 6);
        }

        [Fact]
        public void VaoColadoNoNo_ZonaMenorQueMeioBloco()
        {
            var doInicio = PosicaoNoTrecho.Batentes(SoInteiros(279, Porta(5, 96))).Single(batente => batente.LadoDoInicioDoVao);

            Assert.Equal(EncontroComOBatente.VaoPertoDoNo, doInicio.Encontro);
            Assert.Null(doInicio.IndiceDaPeca);
            Assert.Equal(5, doInicio.ZonaDeForaCm, 6);
        }

        [Fact]
        public void PecaInteiraDentroDoVao_EReconhecida()
        {
            var candidato = SoInteiros(279, Porta(100, 190));

            Assert.NotNull(PosicaoNoTrecho.VaoQueContem(candidato, 3)); // 120–159
            Assert.Null(PosicaoNoTrecho.VaoQueContem(candidato, 2));    // 80–119 cruza o batente
        }

        [Fact]
        public void PlantaModular_PortaA12cmDoT_ChegaAoSegmentoA4cmDaPonta()
        {
            // A parede 1136438 nasce no T da 1136437: o segmento começa na face (7) + junta (1) = 8; o batente está em 12.
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            var eixos = PlantasComAberturas.Modular();
            var paredes = eixos.ToDictionary(eixo => eixo.Id);
            var grafo = MontadorDeGrafo.Montar(eixos, configuracao.Tolerancias);
            var linhas = MontadorDeLinhas.Montar(grafo, paredes, configuracao.Tolerancias.EspessuraDoNucleoCm);

            var segmentos = linhas
                .SelectMany(linha => MontadorDeSegmentos.Montar(linha, BlocosDe14, paredes,
                                                                no => DecisaoDeQuemPassaPorRegra(no, paredes, configuracao),
                                                                configuracao, $"Linha {linha.Id}").Segmentos)
                .Select(posicionado => posicionado.Segmento)
                .ToList();

            var (segmento, vao) = segmentos.SelectMany(seg => seg.Vaos.Select(vaoDoSegmento => (seg, vaoDoSegmento)))
                                           .Single(item => item.vaoDoSegmento.AberturaId == "1149855");

            var distanciaAPontaMaisPerto = Math.Min(vao.InicioCm, segmento.ComprimentoCm - vao.FimCm);
            Assert.Equal(4, distanciaAPontaMaisPerto, 6);
            Assert.Equal(91, vao.LarguraCm, 6);
            Assert.Equal(1, segmento.NumeroDaFiada);

            // Todas as 7 aberturas chegam a algum segmento.
            Assert.Equal(7, segmentos.SelectMany(seg => seg.Vaos).Select(vaoDoSegmento => vaoDoSegmento.AberturaId).Distinct().Count());
        }

        // ─── Etapa C: regras ──────────────────────────────────────────────────────────────────────────────────────

        private static double CustoDaRegraDoBatente(Candidato candidato)
            => new Core.PrimeiraFiada.Regras.Preferencias.PecaNoBatente()
                .Avaliar(candidato, new ContextoDeAvaliacao(candidato.Segmento, ConfiguracaoPrimeiraFiada.Fabrica())).Custo;

        [Fact]
        public void SobraDe20ViraUm19_SobraDe9ForaDaRegra()
        {
            // Batente 100: o 39 de 80–119 deixa 20 por fora → 19 com a junta de 2 (faixa ideal). Batente 190: sobra 9 → ruim.
            Assert.Equal(BlocosDe14.Pesos.PecaRuimNoBatente, CustoDaRegraDoBatente(SoInteiros(279, Porta(100, 190))), 6);
            Assert.Equal(19, Core.PrimeiraFiada.Regras.Preferencias.PecaNoBatente
                .PecaParaASobra(20, BlocosDe14, ConfiguracaoPrimeiraFiada.Fabrica())!.Value.peca.ComprimentoCm);
        }

        [Fact]
        public void Inteiros_FaceandoOsDoisBatentes_SemCusto()
        {
            // Batentes em 79 e 160: o 39 de 40–79 termina num e o de 160–199 começa no outro.
            var candidato = SoInteiros(279, Porta(79, 160));

            Assert.Equal(0, CustoDaRegraDoBatente(candidato), 6);
            Assert.Equal(LugarDaPeca.NoBatente, PosicaoNoTrecho.Lugar(candidato, 1));
            Assert.Equal(LugarDaPeca.NoVao, PosicaoNoTrecho.Lugar(candidato, 2));
        }

        [Fact]
        public void CompensadorFaceandoOBatente_PagaOPesoEDentroDoVaoNaoPagaForaDoMeio()
        {
            // 39 + 4 + 39 + ...: o 4 em 40–44 faceia o batente em 44.
            var segmento = new SegmentoDeModulacao(BlocosDe14, 4 * 40 + 5 - 1, TipoDePonta.Encontro, TipoDePonta.Encontro, "teste",
                                                   vaos: new[] { Porta(44, 125) });
            var inteiro = BlocosDe14.Principal(PapelPeca.Inteiro)!;
            var quatro = BlocosDe14.Pecas.Single(peca => peca.ComprimentoCm == 4);
            var candidato = new Candidato(segmento, new[] { inteiro, quatro, inteiro, inteiro, inteiro });

            Assert.Equal(BlocosDe14.Pesos.PecaRuimNoBatente, CustoDaRegraDoBatente(candidato), 6);

            // O mesmo 4 dentro do vão: lugar "no vão", sem "fora do meio".
            var dentro = new Candidato(segmento, new[] { inteiro, inteiro, quatro, inteiro, inteiro });
            Assert.Equal(LugarDaPeca.NoVao, PosicaoNoTrecho.Lugar(dentro, 2));
            var foraDoMeio = new Core.PrimeiraFiada.Regras.Preferencias.PecaForaDoMeioDaParede()
                .Avaliar(dentro, new ContextoDeAvaliacao(segmento, ConfiguracaoPrimeiraFiada.Fabrica()));
            Assert.Equal(0, foraDoMeio.Custo, 6);
        }

        [Fact]
        public void ConfiguracaoDoFormato1_RecebeAsColunasDasAberturasDaFabrica()
        {
            // Gravação antiga: tabela sem NoBatente/NoVao e o 39 com custo no trecho alterado pelo usuário.
            const string json = """{ "Versao": 1, "Linhas": { "14": { "Pecas": { "39": { "NoTrecho": 3, "NaQuina": 0, "NaPontaLivre": 0 } } } } }""";

            var leitura = ConfiguracaoSerializador.DeJson(json);
            var pecas = leitura.Configuracao.Linhas["14x39"].Pecas;

            Assert.Equal(ConfiguracaoPrimeiraFiada.VersaoAtual, leitura.Configuracao.Versao);
            Assert.Equal(3, pecas[39].NoTrecho);         // ajuste do usuário mantido
            Assert.Equal(0, pecas[39].NoBatente);         // coluna nova da fábrica
            Assert.Null(pecas[4].NoBatente);              // 4 nunca no batente
            Assert.Null(pecas[19].NoBatente);             // 19 nunca inteiro faceando…
            Assert.Equal(0, pecas[19].SobraNoBatente);    // …mas é a sobra boa do recorte
            Assert.Equal(Core.PrimeiraFiada.Linhas.Linha14x39.CustoDasPecas.Da(4).NoVao, pecas[4].NoVao); // coluna nova da fábrica
        }

        // ─── Etapa D: gerador acerta o batente ────────────────────────────────────────────────────────────────────

        private static (Candidato candidato, double custoDoBatente) ModularComPorta(double comprimento, double inicio, double fim)
        {
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            var segmento = new SegmentoDeModulacao(BlocosDe14, comprimento, TipoDePonta.Encontro, TipoDePonta.Encontro, "teste",
                                                   vaos: new[] { Porta(inicio, fim) });
            var escolhido = AvaliadorDeModulacao.Modular(segmento, configuracao).Escolhido!;
            var custoDoBatente = escolhido.Parcelas.Where(parcela => parcela.RegraId == "peca-no-batente").Sum(parcela => parcela.Custo);
            return (escolhido.Candidato, custoDoBatente);
        }

        [Fact]
        public void PortaForaDoPassoDosInteiros_GeradorAcertaOsDoisBatentes()
        {
            // Só com inteiros os batentes 100 e 190 ficariam com sobras de 20 e 9 (teste da etapa C). O gerador por zonas acerta.
            var (candidato, custoDoBatente) = ModularComPorta(279, 100, 190);

            Assert.Equal(0, custoDoBatente, 6);
            Assert.All(PosicaoNoTrecho.Batentes(candidato), batente => Assert.NotEqual(EncontroComOBatente.VaoPertoDoNo, batente.Encontro));
            Assert.All(candidato.JuntasVariaveis(), junta => Assert.InRange(junta.LarguraCm, 0.5, 2.0));
        }

        [Fact]
        public void BatenteQuaseNoPasso_AjusteSoNaJuntaAoLadoDaPecaDoBatente()
        {
            // Batente em 99,6: antes da peça do batente cabem 39 + 39 com 0,6 cm a mais, que vão todos para a junta ao lado dela
            // (1,6 cm, na faixa ideal). Com 1,6 cm a mais (batente em 100,6) a junta passaria de 2 cm e o ajuste seria distribuído.
            var (candidato, custoDoBatente) = ModularComPorta(279, 99.6, 189.6);

            Assert.Equal(0, custoDoBatente, 6);
            var juntasDoLadoDeFora = candidato.JuntasVariaveis().Where(junta => junta.FimCm <= 99.6).ToList();
            Assert.True(juntasDoLadoDeFora.Count <= 1, $"ajuste espalhado: {candidato.DescricaoDasJuntasVariaveis()}");
            Assert.All(juntasDoLadoDeFora, junta => Assert.InRange(junta.LarguraCm, 0.5, 2.0));
        }

        [Fact]
        public void PlantaModular_SoOBatenteImpossivelFicaForaDaRegra()
        {
            // Única exceção: a janela 1150139, a 29 cm do canto pelo lado de fora na 2ª fiada (nenhuma peça do batente + quina cabe).
            var plano = PlanejadorComPrevisao.Planejar(PlantasComAberturas.Modular(), ConfiguracaoPrimeiraFiada.Fabrica(), PlantasComAberturas.ProcessadasDaModular());

            var foraDaRegra = plano.Linhas
                .SelectMany(linha => linha.PrimeiraFiada.Resultados.Concat(linha.SegundaFiadaPrevista.Resultados))
                .Where(resultado => resultado.Escolhido != null)
                .Sum(resultado => resultado.Escolhido!.Parcelas.Where(parcela => parcela.RegraId == "peca-no-batente").Sum(parcela => parcela.Custo));

            Assert.True(foraDaRegra <= BlocosDe14.Pesos.PecaRuimNoBatente, $"custo de batentes fora da regra: {foraDaRegra}");
            Assert.All(plano.Linhas, linha => Assert.True(linha.PrimeiraFiada.Completa && linha.SegundaFiadaPrevista.Completa));
        }

        [Fact]
        public void AberturasDesligadas_LancamentoIgualAoDaPlantaSemAberturas()
        {
            var desligadas = ConfiguracaoPrimeiraFiada.Fabrica();
            desligadas.Aberturas.ConsiderarNaModulacao = false;
            var processadas = PlantasComAberturas.ProcessadasDaModular();

            var comAberturasDesligadas = PlanejadorComPrevisao.Planejar(PlantasComAberturas.Modular(), desligadas, processadas);
            var semAberturas = PlanejadorComPrevisao.Planejar(
                PlantasComAberturas.Modular().Select(eixo => new EixoDeParede(eixo.Id, eixo.Inicio, eixo.Fim, eixo.EspessuraCm, eixo.Ordem)),
                ConfiguracaoPrimeiraFiada.Fabrica(), processadas);

            static string Retrato(PlanoDaPrimeiraFiada plano) => string.Join("\n", plano.Linhas.Select(linha =>
                string.Join(" ", linha.PrimeiraFiada.Pecas.Concat(linha.SegundaFiadaPrevista.Pecas).Select(peca => $"{peca.Peca.ComprimentoCm}@{peca.InicioNaLinhaCm:F2}"))));

            Assert.Equal(Retrato(semAberturas), Retrato(comAberturasDesligadas));
            Assert.All(comAberturasDesligadas.Linhas.SelectMany(linha => linha.PrimeiraFiada.Entrada.Segmentos), posicionado => Assert.False(posicionado.Segmento.TemVaos));
        }

        private static IReadOnlySet<string> DecisaoDeQuemPassaPorRegra(No no, IReadOnlyDictionary<string, EixoDeParede> paredes, ConfiguracaoPrimeiraFiada configuracao)
            => Core.PrimeiraFiada.Regras.QuemPassa.DecisaoDeQuemPassa.PorRegra(no, paredes, configuracao.QuemPassa);
    }
}
