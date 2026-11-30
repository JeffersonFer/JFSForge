using JFSForge.Core.PrimeiraFiada.Catalogo;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Linhas;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    public class ConfiguracaoTests
    {
        [Fact]
        public void Fabrica_TemOsPadroesDecididos()
        {
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();

            Assert.Equal(RegraDoL.Horizontal, configuracao.QuemPassa.CantoL);
            Assert.Equal(RegraDoT.Cabeca, configuracao.QuemPassa.T);
            Assert.Equal(ModoDeOtimizacao.ComLimiar, configuracao.Otimizacao.Modo);
            Assert.Equal(ComportamentoForaDoModulo.DistribuirNasJuntas, configuracao.ForaDoModulo.Comportamento);
            Assert.Equal(Tolerancias.FaixaParalelismo.Fabrica, configuracao.Tolerancias.ParalelismoGraus);
            Assert.Empty(configuracao.Validar());
        }

        [Fact]
        public void Catalogo_DeFabricaCobreTodasAsPecasDeTodasAsLinhas()
        {
            var catalogo = CatalogoDeTipos.Fabrica();

            foreach (var linha in RegistroDeLinhas.Todas)
            foreach (var peca in linha.Pecas)
                Assert.Equal(peca.TipoDeFabrica, catalogo.NomeDoTipo(linha.Id, peca.ComprimentoCm));

            Assert.Equal("TBL14X39", catalogo.NomeDoTipo("14x39", 39));
            Assert.Null(catalogo.NomeDoTipo("14x39", 29));
            Assert.Null(catalogo.NomeDoTipo("99", 39));
        }

        [Fact]
        public void Json_IdaEVoltaPreservaOsValores()
        {
            var original = ConfiguracaoPrimeiraFiada.Fabrica();
            original.QuemPassa.CantoL = RegraDoL.MaisLonga;
            original.Otimizacao.Modo = ModoDeOtimizacao.Livre;
            original.Tolerancias.ParalelismoGraus = 1.2;
            original.Catalogo.Definir("14x39", 39, "BLOCO 14X39 ESCRITORIO");
            original.Regras["compensador-na-ponta-livre"] = new AjusteDeRegra { Ligada = false, Peso = 5 };

            var lido = ConfiguracaoSerializador.DeJson(ConfiguracaoSerializador.ParaJson(original));

            Assert.Empty(lido.Avisos);
            Assert.Equal(RegraDoL.MaisLonga, lido.Configuracao.QuemPassa.CantoL);
            Assert.Equal(ModoDeOtimizacao.Livre, lido.Configuracao.Otimizacao.Modo);
            Assert.Equal(1.2, lido.Configuracao.Tolerancias.ParalelismoGraus);
            Assert.Equal("BLOCO 14X39 ESCRITORIO", lido.Configuracao.Catalogo.NomeDoTipo("14x39", 39));
            Assert.False(lido.Configuracao.Regras["compensador-na-ponta-livre"].Ligada);
            Assert.Equal(5, lido.Configuracao.Regras["compensador-na-ponta-livre"].Peso);
        }

        [Fact]
        public void Json_EnumsSaoGravadosPeloNome()
        {
            var json = ConfiguracaoSerializador.ParaJson(ConfiguracaoPrimeiraFiada.Fabrica());

            Assert.Contains("\"Horizontal\"", json);
            Assert.Contains("\"ComLimiar\"", json);
        }

        [Fact]
        public void Json_OpcoesAusentesFicamComOValorDeFabrica()
        {
            // Simula uma configuração gravada antes de existirem a otimização e as tolerâncias.
            const string antigo = "{ \"Versao\": 1, \"QuemPassa\": { \"CantoL\": \"Vertical\" } }";

            var lido = ConfiguracaoSerializador.DeJson(antigo);

            Assert.Equal(RegraDoL.Vertical, lido.Configuracao.QuemPassa.CantoL);
            Assert.Equal(RegraDoT.Cabeca, lido.Configuracao.QuemPassa.T);
            Assert.Equal(ModoDeOtimizacao.ComLimiar, lido.Configuracao.Otimizacao.Modo);
            Assert.Equal(Tolerancias.FaixaMargemDeVizinhas.Fabrica, lido.Configuracao.Tolerancias.MargemDeVizinhasCm);
            Assert.Equal("TBL19X39", lido.Configuracao.Catalogo.NomeDoTipo("19x39", 39));
        }

        [Fact]
        public void Json_CatalogoGravadoParcialMantemAsDemaisPecasDeFabrica()
        {
            const string parcial = "{ \"Catalogo\": { \"Tipos\": { \"14\": { \"39\": \"MEU 39\" } } } }";

            var lido = ConfiguracaoSerializador.DeJson(parcial);

            Assert.Equal("MEU 39", lido.Configuracao.Catalogo.NomeDoTipo("14x39", 39));
            Assert.Equal("TBL14X34", lido.Configuracao.Catalogo.NomeDoTipo("14x39", 34));
            Assert.Equal("TBL19X39", lido.Configuracao.Catalogo.NomeDoTipo("19x39", 39));
        }

        [Fact]
        public void Json_LinhasComIdAntigoPassamParaEspessuraPorComprimento()
        {
            // Formato 3: linhas "14" e "19" (D22: viram "14x39" e "19x39", com os ajustes do usuário).
            const string json = """{ "Versao": 3, "Linhas": { "14": { "Pecas": { "9": { "NoTrecho": 77 } } } }, "Catalogo": { "Tipos": { "19": { "39": "MEU 19" } } } }""";

            var configuracao = ConfiguracaoSerializador.DeJson(json).Configuracao;

            Assert.Equal(new[] { "14x39", "19x39" }, configuracao.Linhas.Keys.OrderBy(id => id));
            Assert.Equal(77, configuracao.Linhas["14x39"].Pecas[9].NoTrecho);
            Assert.Equal("MEU 19", configuracao.Catalogo.NomeDoTipo("19x39", 39));
            Assert.Null(configuracao.Catalogo.NomeDoTipo("19", 39));
        }

        [Fact]
        public void PecaDesligada_OInteiroNuncaEDesligado()
        {
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            var pecas = configuracao.Linhas["14x39"].Pecas;
            pecas[39] = pecas[39] with { UsarEntreOsNos = false };
            pecas[54] = pecas[54] with { UsarEntreOsNos = false };

            var lida = ConfiguracaoSerializador.DeJson(ConfiguracaoSerializador.ParaJson(configuracao)).Configuracao;

            Assert.True(lida.Linhas["14x39"].Pecas[39].UsarEntreOsNos);
            Assert.False(lida.Linhas["14x39"].Pecas[54].UsarEntreOsNos);
            Assert.DoesNotContain(lida.LinhaPorEspessura(14)!.PecasEntreOsNos, peca => peca.ComprimentoCm == 54);
            Assert.Contains(lida.LinhaPorEspessura(14)!.Pecas, peca => peca.ComprimentoCm == 54); // o 54 do T continua
        }

        [Fact]
        public void Json_ValoresForaDaFaixaSaoAjustadosComAviso()
        {
            const string json = "{ \"Tolerancias\": { \"ParalelismoGraus\": 30, \"MargemDeVizinhasCm\": 5 } }";

            var lido = ConfiguracaoSerializador.DeJson(json);

            Assert.Equal(Tolerancias.FaixaParalelismo.Maximo, lido.Configuracao.Tolerancias.ParalelismoGraus);
            Assert.Equal(Tolerancias.FaixaMargemDeVizinhas.Minimo, lido.Configuracao.Tolerancias.MargemDeVizinhasCm);
            Assert.Equal(2, lido.Avisos.Count);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Json_VazioDevolveFabricaSemAviso(string? json)
        {
            var lido = ConfiguracaoSerializador.DeJson(json);

            Assert.Empty(lido.Avisos);
            Assert.Equal(RegraDoL.Horizontal, lido.Configuracao.QuemPassa.CantoL);
        }

        [Fact]
        public void Json_InvalidoDevolveFabricaComAviso()
        {
            var lido = ConfiguracaoSerializador.DeJson("{ isto não é json");

            Assert.Single(lido.Avisos);
            Assert.Equal(RegraDoL.Horizontal, lido.Configuracao.QuemPassa.CantoL);
        }

        [Fact]
        public void Json_VersaoMaisNovaCarregaComAviso()
        {
            var lido = ConfiguracaoSerializador.DeJson("{ \"Versao\": 99, \"OpcaoDoFuturo\": true }");

            Assert.Single(lido.Avisos);
            Assert.Contains("mais nova", lido.Avisos[0]);
        }

        [Fact]
        public void FaixaValida_NaNVoltaAoValorDeFabrica()
        {
            Assert.Equal(Tolerancias.FaixaParalelismo.Fabrica, Tolerancias.FaixaParalelismo.Ajustar(double.NaN));
        }

        [Fact]
        public void Avancado_TabelaDePecasVaiEVoltaNoJson()
        {
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            configuracao.Linhas["14x39"].Pecas[9] = configuracao.Linhas["14x39"].Pecas[9] with { NoTrecho = 99 };
            configuracao.Linhas["14x39"].Pesos = configuracao.Linhas["14x39"].Pesos with { AmarracaoFraca = 77 };
            configuracao.AlturaDaFiadaCm = 25;

            var lida = ConfiguracaoSerializador.DeJson(ConfiguracaoSerializador.ParaJson(configuracao)).Configuracao;

            Assert.Equal(99, lida.Linhas["14x39"].Pecas[9].NoTrecho);
            Assert.Equal(77, lida.Linhas["14x39"].Pesos.AmarracaoFraca);
            Assert.Equal(25, lida.AlturaDaFiadaCm);
            Assert.Equal(99, lida.LinhaPorEspessura(14)!.CustoDasPecas.Da(9).NoTrecho);
        }

        [Fact]
        public void Avancado_LerJsonNuncaAlteraATabelaDeFabrica()
        {
            // A tabela de fábrica (Linha14x39.CustoDasPecas) é compartilhada: a configuração precisa trabalhar numa cópia.
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            configuracao.Linhas["14x39"].Pecas[4] = configuracao.Linhas["14x39"].Pecas[4] with { NoTrecho = 555 };
            ConfiguracaoSerializador.DeJson(ConfiguracaoSerializador.ParaJson(configuracao));

            Assert.Equal(15, Core.PrimeiraFiada.Linhas.Linha14x39.CustoDasPecas.Da(4).NoTrecho);
            Assert.Equal(15, ConfiguracaoPrimeiraFiada.Fabrica().Linhas["14x39"].Pecas[4].NoTrecho);
        }

        [Fact]
        public void Avancado_ValoresNegativosSaoCorrigidosEPecaAusenteVoltaDeFabrica()
        {
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            configuracao.Linhas["14x39"].Pecas[39] = configuracao.Linhas["14x39"].Pecas[39] with { NoTrecho = -5 };
            configuracao.Linhas["14x39"].Pecas.Remove(34);

            var correcoes = configuracao.Validar();

            Assert.Equal(0, configuracao.Linhas["14x39"].Pecas[39].NoTrecho);
            Assert.Equal(10, configuracao.Linhas["14x39"].Pecas[34].NoTrecho);
            Assert.NotEmpty(correcoes);
        }


        [Fact]
        public void Avancado_ProibirUmaPecaNumLugarSobreviveAoJson()
        {
            // "Proibida" é null; o serializador omite nulos, então esses campos precisam ser gravados mesmo assim.
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            configuracao.Linhas["14x39"].Pecas[34] = configuracao.Linhas["14x39"].Pecas[34] with { NaPontaLivre = null };
            configuracao.Linhas["14x39"].Pecas[4] = configuracao.Linhas["14x39"].Pecas[4] with { NaPontaLivre = 15 };

            var lida = ConfiguracaoSerializador.DeJson(ConfiguracaoSerializador.ParaJson(configuracao)).Configuracao;

            Assert.Null(lida.Linhas["14x39"].Pecas[34].NaPontaLivre);
            Assert.Equal(15, lida.Linhas["14x39"].Pecas[4].NaPontaLivre);
        }

    }
}
