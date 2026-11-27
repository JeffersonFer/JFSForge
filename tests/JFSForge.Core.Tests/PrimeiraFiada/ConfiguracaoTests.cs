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

            Assert.Equal("TBL14X39", catalogo.NomeDoTipo("14", 39));
            Assert.Null(catalogo.NomeDoTipo("14", 29));
            Assert.Null(catalogo.NomeDoTipo("99", 39));
        }

        [Fact]
        public void Json_IdaEVoltaPreservaOsValores()
        {
            var original = ConfiguracaoPrimeiraFiada.Fabrica();
            original.QuemPassa.CantoL = RegraDoL.MaisLonga;
            original.Otimizacao.Modo = ModoDeOtimizacao.Livre;
            original.Tolerancias.ParalelismoGraus = 1.2;
            original.Catalogo.Definir("14", 39, "BLOCO 14X39 ESCRITORIO");
            original.Regras["compensador-na-ponta-livre"] = new AjusteDeRegra { Ligada = false, Peso = 5 };

            var lido = ConfiguracaoSerializador.DeJson(ConfiguracaoSerializador.ParaJson(original));

            Assert.Empty(lido.Avisos);
            Assert.Equal(RegraDoL.MaisLonga, lido.Configuracao.QuemPassa.CantoL);
            Assert.Equal(ModoDeOtimizacao.Livre, lido.Configuracao.Otimizacao.Modo);
            Assert.Equal(1.2, lido.Configuracao.Tolerancias.ParalelismoGraus);
            Assert.Equal("BLOCO 14X39 ESCRITORIO", lido.Configuracao.Catalogo.NomeDoTipo("14", 39));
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
            Assert.Equal("TBL19X39", lido.Configuracao.Catalogo.NomeDoTipo("19", 39));
        }

        [Fact]
        public void Json_CatalogoGravadoParcialMantemAsDemaisPecasDeFabrica()
        {
            const string parcial = "{ \"Catalogo\": { \"Tipos\": { \"14\": { \"39\": \"MEU 39\" } } } }";

            var lido = ConfiguracaoSerializador.DeJson(parcial);

            Assert.Equal("MEU 39", lido.Configuracao.Catalogo.NomeDoTipo("14", 39));
            Assert.Equal("TBL14X34", lido.Configuracao.Catalogo.NomeDoTipo("14", 34));
            Assert.Equal("TBL19X39", lido.Configuracao.Catalogo.NomeDoTipo("19", 39));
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
            configuracao.Linhas["14"].Pecas[9] = configuracao.Linhas["14"].Pecas[9] with { NoTrecho = 99 };
            configuracao.Linhas["14"].Pesos = configuracao.Linhas["14"].Pesos with { AmarracaoFraca = 77 };
            configuracao.AlturaDaFiadaCm = 25;

            var lida = ConfiguracaoSerializador.DeJson(ConfiguracaoSerializador.ParaJson(configuracao)).Configuracao;

            Assert.Equal(99, lida.Linhas["14"].Pecas[9].NoTrecho);
            Assert.Equal(77, lida.Linhas["14"].Pesos.AmarracaoFraca);
            Assert.Equal(25, lida.AlturaDaFiadaCm);
            Assert.Equal(99, lida.LinhaPorEspessura(14)!.CustoDasPecas.Da(9).NoTrecho);
        }

        [Fact]
        public void Avancado_LerJsonNuncaAlteraATabelaDeFabrica()
        {
            // A tabela de fábrica (Linha14.CustoDasPecas) é compartilhada: a configuração precisa trabalhar numa cópia.
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            configuracao.Linhas["14"].Pecas[4] = configuracao.Linhas["14"].Pecas[4] with { NoTrecho = 555 };
            ConfiguracaoSerializador.DeJson(ConfiguracaoSerializador.ParaJson(configuracao));

            Assert.Equal(10, Core.PrimeiraFiada.Linhas.Linha14.CustoDasPecas.Da(4).NoTrecho);
            Assert.Equal(10, ConfiguracaoPrimeiraFiada.Fabrica().Linhas["14"].Pecas[4].NoTrecho);
        }

        [Fact]
        public void Avancado_ValoresNegativosSaoCorrigidosEPecaAusenteVoltaDeFabrica()
        {
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            configuracao.Linhas["14"].Pecas[39] = configuracao.Linhas["14"].Pecas[39] with { NoTrecho = -5 };
            configuracao.Linhas["14"].Pecas.Remove(34);

            var correcoes = configuracao.Validar();

            Assert.Equal(0, configuracao.Linhas["14"].Pecas[39].NoTrecho);
            Assert.Equal(10, configuracao.Linhas["14"].Pecas[34].NoTrecho);
            Assert.NotEmpty(correcoes);
        }


        [Fact]
        public void Avancado_ProibirUmaPecaNumLugarSobreviveAoJson()
        {
            // "Proibida" é null; o serializador omite nulos, então esses campos precisam ser gravados mesmo assim.
            var configuracao = ConfiguracaoPrimeiraFiada.Fabrica();
            configuracao.Linhas["14"].Pecas[34] = configuracao.Linhas["14"].Pecas[34] with { NaPontaLivre = null };
            configuracao.Linhas["14"].Pecas[4] = configuracao.Linhas["14"].Pecas[4] with { NaPontaLivre = 15 };

            var lida = ConfiguracaoSerializador.DeJson(ConfiguracaoSerializador.ParaJson(configuracao)).Configuracao;

            Assert.Null(lida.Linhas["14"].Pecas[34].NaPontaLivre);
            Assert.Equal(15, lida.Linhas["14"].Pecas[4].NaPontaLivre);
        }

    }
}
