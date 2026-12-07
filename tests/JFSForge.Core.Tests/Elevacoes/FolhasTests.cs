using JFSForge.Core.Elevacoes;

namespace JFSForge.Core.Tests.Elevacoes
{
    public class FolhasTests
    {
        private static VistaAMontar Vista(long id, double largura, double altura = 10) => new(id, largura, altura);

        private static FormatoDeFolha Formato(long id, double largura, double altura) => new() { Id = id, LarguraCm = largura, AlturaCm = altura };

        /// <summary>Sem margens nem carimbo: a área útil é o formato inteiro.</summary>
        private static ConfiguracaoDasFolhas Limpa(double espacamento) => new()
        {
            MargemEsquerdaCm = 0, MargemDireitaCm = 0, MargemSuperiorCm = 0, MargemInferiorCm = 0,
            CarimboLarguraCm = 0, CarimboAlturaCm = 0, EspacamentoHorizontalCm = espacamento, EspacamentoVerticalCm = espacamento,
        };

        /// <summary>Um formato só, sem margens nem carimbo; devolve as vistas de cada folha.</summary>
        private static (List<List<VistaNaFolha>> Folhas, Montagem Montagem) Montar(VistaAMontar[] vistas, double largura, double altura, double espacamento)
        {
            var montagem = MontagemDeFolhas.Montar(vistas, new[] { Formato(1, largura, altura) }, Limpa(espacamento));
            return (montagem.Folhas.Select(folha => folha.Vistas).ToList(), montagem);
        }

        [Fact]
        public void Linha_pula_a_que_nao_cabe_e_a_proxima_linha_recomeca_pelas_puladas()
        {
            // Área 100 de largura: 1 (60) + 3 (30) na primeira linha; 2 (50) e 4 (40) na segunda.
            var (folhas, montagem) = Montar(new[] { Vista(1, 60), Vista(2, 50), Vista(3, 30), Vista(4, 40) }, 100, 100, 5);

            var folha = Assert.Single(folhas);
            Assert.Equal(new long[] { 1, 3, 2, 4 }, folha.Select(vista => vista.Id));
            Assert.Equal(new VistaNaFolha(1, 0, 0), folha[0]);
            Assert.Equal(new VistaNaFolha(3, 65, 0), folha[1]);
            Assert.Equal(new VistaNaFolha(2, 0, 15), folha[2]);
            Assert.Equal(new VistaNaFolha(4, 55, 15), folha[3]);
            Assert.Empty(montagem.MaioresQueAArea);
        }

        [Fact]
        public void Vistas_da_linha_ficam_alinhadas_pela_base()
        {
            var (folhas, montagem) = Montar(new[] { Vista(1, 20, 30), Vista(2, 20, 10) }, 100, 100, 2);

            var folha = Assert.Single(folhas);
            Assert.Equal(0, folha[0].Topo);
            Assert.Equal(20, folha[1].Topo);
        }

        [Fact]
        public void Abre_outra_folha_quando_a_altura_acaba()
        {
            var (folhas, montagem) = Montar(new[] { Vista(1, 80, 40), Vista(2, 80, 40), Vista(3, 80, 40) }, 100, 85, 5);

            Assert.Equal(2, folhas.Count);
            Assert.Equal(new long[] { 1, 2 }, folhas[0].Select(vista => vista.Id));
            Assert.Equal(45, folhas[0][1].Topo);
            Assert.Equal(new long[] { 3 }, folhas[1].Select(vista => vista.Id));
        }

        [Fact]
        public void Vista_maior_que_a_area_vai_sozinha_e_as_outras_seguem()
        {
            var (folhas, montagem) = Montar(new[] { Vista(1, 150), Vista(2, 30), Vista(3, 30) }, 100, 100, 5);

            Assert.Equal(2, folhas.Count);
            Assert.Equal(new long[] { 2, 3 }, folhas[0].Select(vista => vista.Id));
            Assert.Equal(new VistaNaFolha(1, 0, 0), Assert.Single(folhas[1]));
            Assert.Equal(new long[] { 1 }, montagem.MaioresQueAArea);
        }

        [Fact]
        public void Sem_vistas_nao_ha_folhas()
        {
            Assert.Empty(Montar(Array.Empty<VistaAMontar>(), 100, 100, 5).Folhas);
        }

        [Fact]
        public void Linha_nao_entra_no_quadro_do_carimbo()
        {
            var configuracao = Limpa(0);
            configuracao.CarimboLarguraCm = 30;
            configuracao.CarimboAlturaCm = 20;
            var formato = new[] { Formato(1, 100, 100) };

            // A segunda linha (75 a 95) passa pela altura do carimbo (80 a 100): só vai até 70 de largura.
            var larga = MontagemDeFolhas.Montar(new[] { Vista(1, 100, 75), Vista(2, 80, 20) }, formato, configuracao);
            var estreita = MontagemDeFolhas.Montar(new[] { Vista(1, 100, 75), Vista(2, 70, 20) }, formato, configuracao);

            Assert.Equal(2, larga.Folhas.Count);
            Assert.Equal(new long[] { 1, 2 }, Assert.Single(estreita.Folhas).Vistas.Select(vista => vista.Id));
        }

        [Fact]
        public void Margens_e_carimbo_saem_da_area_util()
        {
            var configuracao = new ConfiguracaoDasFolhas
            {
                MargemEsquerdaCm = 2, MargemDireitaCm = 1, MargemSuperiorCm = 1, MargemInferiorCm = 1, CarimboLarguraCm = 18, CarimboAlturaCm = 12,
            };
            var formato = Formato(1, 84.1, 59.4);

            Assert.Equal((81.1, 57.4), (Math.Round(configuracao.AreaUtil(formato).Largura, 3), Math.Round(configuracao.AreaUtil(formato).Altura, 3)));
            Assert.Equal(new QuadroLivre(17, 57.4 - 11, 57.4), Assert.Single(configuracao.Livres(formato, ultima: true)));
        }

        [Fact]
        public void Usa_o_maior_formato_e_reduz_a_ultima_folha_para_o_menor_que_cabe()
        {
            var formatos = new[] { Formato(50, 50, 50), Formato(100, 100, 100) };

            var montagem = MontagemDeFolhas.Montar(new[] { Vista(1, 100, 60), Vista(2, 100, 60), Vista(3, 45, 45) }, formatos, Limpa(0));

            Assert.Equal(new long[] { 100, 100, 50 }, montagem.Folhas.Select(folha => folha.Formato));
            Assert.Equal(new long[] { 3 }, montagem.Folhas[2].Vistas.Select(vista => vista.Id));
        }

        [Fact]
        public void Tudo_numa_folha_so_usa_o_menor_formato_que_cabe()
        {
            var formatos = new[] { Formato(100, 100, 100), Formato(60, 60, 60), Formato(30, 30, 30) };

            var montagem = MontagemDeFolhas.Montar(new[] { Vista(1, 40, 20), Vista(2, 15, 20) }, formatos, Limpa(1));

            Assert.Equal(60, Assert.Single(montagem.Folhas).Formato);
        }

        [Fact]
        public void Quantitativo_deixa_a_faixa_da_direita_livre_na_ultima_folha()
        {
            var configuracao = Limpa(0);
            configuracao.Quantitativo = true;
            configuracao.QuantitativoLarguraCm = 30;

            // Na primeira folha a 1 (80) cabe; a 2 (60) vai para a última, que só tem 70 livres.
            var montagem = MontagemDeFolhas.Montar(new[] { Vista(1, 80, 40), Vista(2, 60, 40) }, new[] { Formato(1, 100, 100) }, configuracao);

            Assert.Equal(2, montagem.Folhas.Count);
            Assert.Equal(new long[] { 1 }, montagem.Folhas[0].Vistas.Select(vista => vista.Id));
            Assert.Equal(new long[] { 2 }, montagem.Folhas[1].Vistas.Select(vista => vista.Id));
            Assert.False(montagem.QuantitativoSemEspaco);
        }

        [Fact]
        public void Quantitativo_sem_espaco_avisa_e_nao_perde_vista()
        {
            var configuracao = Limpa(0);
            configuracao.Quantitativo = true;
            configuracao.QuantitativoLarguraCm = 30;

            var montagem = MontagemDeFolhas.Montar(new[] { Vista(1, 80, 40), Vista(2, 80, 40) }, new[] { Formato(1, 100, 100) }, configuracao);

            Assert.Equal(new long[] { 1, 2 }, Assert.Single(montagem.Folhas).Vistas.Select(vista => vista.Id));
            Assert.True(montagem.QuantitativoSemEspaco);
        }

        [Fact]
        public void Ordem_natural_compara_numeros_pelo_valor()
        {
            var ordenados = new[] { "EL-10", "EL-2", "EL-01", "A1", "PAR10", "PAR9" }.OrderBy(texto => texto, OrdemNatural.Comparador).ToList();

            Assert.Equal(new[] { "A1", "EL-01", "EL-2", "EL-10", "PAR9", "PAR10" }, ordenados);
        }

        [Theory]
        [InlineData("EL-01", "EL-02")]
        [InlineData("EL-09", "EL-10")]
        [InlineData("A1.02", "A1.03")]
        [InlineData("E-99", "E-100")]
        [InlineData("ELEV", "ELEV-2")]
        public void Proximo_numero_soma_um_no_ultimo_numero(string numero, string esperado)
        {
            Assert.Equal(esperado, OrdemNatural.ProximoNumero(numero, new[] { numero }));
        }

        [Fact]
        public void Proximo_numero_pula_os_que_ja_existem()
        {
            Assert.Equal("EL-04", OrdemNatural.ProximoNumero("EL-01", new[] { "EL-01", "el-02", "EL-03" }));
        }

        [Theory]
        [InlineData("PAR", "PAR")]
        [InlineData("par", "PAR")]
        [InlineData("AR", "PAR")]
        [InlineData("R1", "PAR")]
        [InlineData("PAR12", "PAR")]
        [InlineData("7", "PAR")]
        [InlineData("VED", "VED")]
        public void Regra_que_pegaria_elevacoes_de_parede_e_recusada(string regra, string prefixo)
        {
            Assert.Equal(prefixo, RegrasDeDetalhePeloNome.PrefixoAtingido(regra, new[] { "PAR", "VED" }));
            Assert.Contains($"prefixo \"{prefixo}\"", RegrasDeDetalhePeloNome.Problema(new[] { "detalhe", regra }, new[] { "PAR", "VED" }));
        }

        [Theory]
        [InlineData("detalhe")]
        [InlineData("PARX")]
        [InlineData("DET-1")]
        [InlineData("1A")]
        public void Regra_fora_dos_nomes_de_parede_passa(string regra)
        {
            Assert.Null(RegrasDeDetalhePeloNome.PrefixoAtingido(regra, new[] { "PAR", "VED" }));
            Assert.Null(RegrasDeDetalhePeloNome.Problema(new[] { regra }, new[] { "PAR", "VED" }));
        }

        [Fact]
        public void Configuracao_recusa_margem_negativa()
        {
            Assert.Null(new ConfiguracaoDasFolhas().Problema());
            Assert.NotNull(new ConfiguracaoDasFolhas { EspacamentoVerticalCm = -1 }.Problema());
            Assert.NotNull(new ConfiguracaoDasFolhas { QuantitativoLarguraCm = 500 }.Problema());
        }

        [Fact]
        public void Espaco_horizontal_entre_vistas_e_vertical_entre_linhas()
        {
            // Largura 100: 1 (40) + 2 (40) com 10 entre elas; 3 (40) vai para a linha de baixo, 3 abaixo da primeira.
            var configuracao = Limpa(0);
            configuracao.EspacamentoHorizontalCm = 10;
            configuracao.EspacamentoVerticalCm = 4;
            var montagem = MontagemDeFolhas.Montar(new[] { Vista(1, 40), Vista(2, 40), Vista(3, 40) }, new[] { Formato(1, 100, 100) }, configuracao);
            var vistas = montagem.Folhas.Single().Vistas;
            Assert.Equal(50, vistas.Single(vista => vista.Id == 2).Esquerda, 6);
            Assert.Equal(14, vistas.Single(vista => vista.Id == 3).Topo, 6);
        }

        [Theory]
        [InlineData(0, 0, 50, 20)]
        [InlineData(100, 100, 100, 40)]
        [InlineData(-100, -100, 0, 0)]
        [InlineData(0, -150, 50, -10)]
        public void Titulo_parte_do_centro_da_crop_em_porcentagem(double horizontal, double vertical, double x, double y)
        {
            var configuracao = new ConfiguracaoDasFolhas { TituloHorizontalPct = horizontal, TituloVerticalPct = vertical };
            var centro = configuracao.CentroDoTitulo(0, 0, 100, 40);
            Assert.Equal(x, centro.X, 6);
            Assert.Equal(y, centro.Y, 6);
        }

        [Fact]
        public void Configuracao_recusa_titulo_fora_do_limite()
        {
            Assert.NotNull(new ConfiguracaoDasFolhas { TituloVerticalPct = -2000 }.Problema());
            Assert.Null(new ConfiguracaoDasFolhas { TituloVerticalPct = -150 }.Problema());
        }

        [Fact]
        public void Linha_alinha_pela_cota_de_referencia()
        {
            // 1: 30 de altura, cota a 20 do topo (10 abaixo); 2: 20 de altura, cota a 5 do topo (15 abaixo).
            // Acima da cota: 20; abaixo: 15 → linha de 35, cota a 20 do topo: 1 no topo 0, 2 no topo 15.
            var configuracao = Limpa(0);
            var montagem = MontagemDeFolhas.Montar(
                new[] { new VistaAMontar(1, 40, 30, 20), new VistaAMontar(2, 40, 20, 5), new VistaAMontar(3, 40, 10) },
                new[] { Formato(1, 100, 100) }, configuracao);
            var vistas = montagem.Folhas.Single().Vistas;
            Assert.Equal(0, vistas.Single(vista => vista.Id == 1).Topo, 6);
            Assert.Equal(15, vistas.Single(vista => vista.Id == 2).Topo, 6);
            // 3 (sem nível) vai para a linha de baixo, que começa em 35.
            Assert.Equal(35, vistas.Single(vista => vista.Id == 3).Topo, 6);
        }

        [Fact]
        public void Sem_alinhar_pelo_nivel_alinha_pela_base()
        {
            var configuracao = Limpa(0);
            configuracao.AlinharPeloNivel = false;
            var montagem = MontagemDeFolhas.Montar(
                new[] { new VistaAMontar(1, 40, 30, 20), new VistaAMontar(2, 40, 20, 5) }, new[] { Formato(1, 100, 100) }, configuracao);
            var vistas = montagem.Folhas.Single().Vistas;
            Assert.Equal(0, vistas.Single(vista => vista.Id == 1).Topo, 6);
            Assert.Equal(10, vistas.Single(vista => vista.Id == 2).Topo, 6);
        }

        [Fact]
        public void Linha_alinhada_que_passa_da_altura_nao_entra()
        {
            // Juntas pelo nível dariam 35 de altura; a folha tem 32: a 2 vai para outra folha.
            var configuracao = Limpa(0);
            var montagem = MontagemDeFolhas.Montar(
                new[] { new VistaAMontar(1, 40, 30, 20), new VistaAMontar(2, 40, 20, 5) }, new[] { Formato(1, 100, 32) }, configuracao);
            Assert.Equal(2, montagem.Folhas.Count);
        }
    }
}
