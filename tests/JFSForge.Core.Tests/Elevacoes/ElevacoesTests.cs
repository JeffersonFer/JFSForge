using JFSForge.Core.Elevacoes;
using JFSForge.Core.PrimeiraFiada.Geometria;

namespace JFSForge.Core.Tests.Elevacoes
{
    public class DadosDasElevacoesTests
    {
        [Fact]
        public void Restaurar_padroes_mexe_so_na_tela_pedida()
        {
            var dados = new DadosDasElevacoes
            {
                Prefixos = new() { ["Parede 14"] = "X" },
                Margens = new MargensDoCrop { LateralCm = 5 },
                RegrasDeDetalhe = new() { "shaft" },
                Detalhes = new() { 7 },
            };
            dados.Folhas.FolhaInicial = 10;
            dados.Folhas.Formatos.Add(new FormatoDeFolha { Id = 3, LarguraCm = 84.1, AlturaCm = 59.4 });
            dados.Folhas.MargemEsquerdaCm = 9;
            dados.Folhas.AlinharPeloNivel = false;
            dados.Categorias[0].Incluir = !dados.Categorias[0].Incluir;

            dados.RestaurarPadroes(TelaComPadroes.Folhas);
            Assert.Equal(10, dados.Folhas.FolhaInicial);
            Assert.Single(dados.Folhas.Formatos);
            Assert.Equal(new ConfiguracaoDasFolhas().MargemEsquerdaCm, dados.Folhas.MargemEsquerdaCm);
            Assert.True(dados.Folhas.AlinharPeloNivel);
            Assert.Equal("X", dados.Prefixos["Parede 14"]);
            Assert.Equal(5, dados.Margens.LateralCm);

            dados.RestaurarPadroes(TelaComPadroes.Numeracao);
            dados.RestaurarPadroes(TelaComPadroes.Crop);
            dados.RestaurarPadroes(TelaComPadroes.Detalhes);
            dados.RestaurarPadroes(TelaComPadroes.Categorias);
            Assert.Empty(dados.Prefixos);
            Assert.Equal(new MargensDoCrop().LateralCm, dados.Margens.LateralCm);
            Assert.Equal(RegrasDeDetalhePeloNome.DeFabrica(), dados.RegrasDeDetalhe);
            Assert.Equal(CategoriasDeParede.DeFabrica().Select(categoria => categoria.Incluir), dados.Categorias.Select(categoria => categoria.Incluir));
            Assert.Equal(new List<long> { 7 }, dados.Detalhes);
        }

        [Fact]
        public void Criar_poe_a_referencia_primeiro_e_ignora_repetidas()
        {
            var dados = new DadosDasElevacoes();

            var conjunto = dados.Criar(10, new long[] { 11, 10, 12, 11 }, elevacao: 99);

            Assert.Equal(new long[] { 10, 11, 12 }, conjunto.Paredes);
            Assert.Same(conjunto, dados.ConjuntoDaParede(12));
            Assert.Same(conjunto, dados.ConjuntoDaElevacao(99));
        }

        [Fact]
        public void Parede_sai_do_conjunto_antigo_e_a_referencia_passa_para_a_que_sobrou()
        {
            var dados = new DadosDasElevacoes();
            var antigo = dados.Criar(1, new long[] { 2, 3 });

            var novo = dados.Criar(5, new long[] { 1 });

            Assert.Equal(new long[] { 2, 3 }, antigo.Paredes);
            Assert.Equal(2, antigo.ParedeDeReferencia);
            Assert.Same(novo, dados.ConjuntoDaParede(1));
        }

        [Fact]
        public void Conjunto_que_fica_vazio_e_desfeito()
        {
            var dados = new DadosDasElevacoes();
            dados.Criar(1, Array.Empty<long>(), elevacao: 50);

            dados.Criar(2, new long[] { 1 });

            Assert.Single(dados.Conjuntos);
            Assert.Null(dados.ConjuntoDaElevacao(50));
        }

        [Fact]
        public void Elevacao_vinculada_de_novo_sai_do_conjunto_anterior()
        {
            var dados = new DadosDasElevacoes();
            var primeiro = dados.Criar(1, Array.Empty<long>(), elevacao: 7);
            var segundo = dados.Criar(2, Array.Empty<long>());

            dados.Vincular(segundo, 7);

            Assert.Null(primeiro.Elevacao);
            Assert.Equal(7, segundo.Elevacao);
        }

        [Fact]
        public void Referencia_nao_sai_pelo_remover_parede()
        {
            var dados = new DadosDasElevacoes();
            var conjunto = dados.Criar(1, new long[] { 2 });

            Assert.False(dados.RemoverParede(conjunto, 1));
            Assert.True(dados.RemoverParede(conjunto, 2));
            Assert.Equal(new long[] { 1 }, conjunto.Paredes);
        }

        [Fact]
        public void Conflitos_acham_conexoes_e_referencias_de_outros_conjuntos()
        {
            var dados = new DadosDasElevacoes();
            var outro = dados.Criar(1, new long[] { 2 });

            var conflitos = dados.Conflitos(new long[] { 5, 2, 1 });

            Assert.Equal(new long[] { 2, 1 }, conflitos.Select(conflito => conflito.Parede));
            Assert.False(conflitos[0].EhReferencia);
            Assert.True(conflitos[1].EhReferencia);
            Assert.All(conflitos, conflito => Assert.Same(outro, conflito.Conjunto));
        }

        [Fact]
        public void Conflitos_ignoram_o_proprio_conjunto_da_operacao()
        {
            var dados = new DadosDasElevacoes();
            var conjunto = dados.Criar(1, new long[] { 2 });

            Assert.Empty(dados.Conflitos(new long[] { 2 }, conjunto.Id));
        }

        [Fact]
        public void Esvazia_so_o_conjunto_que_perde_todas_as_paredes()
        {
            var dados = new DadosDasElevacoes();
            var sozinha = dados.Criar(1, Array.Empty<long>(), elevacao: 50);
            var dupla = dados.Criar(2, new long[] { 3 }, elevacao: 60);
            var alvo = dados.Criar(9, Array.Empty<long>());

            var vazios = dados.ConjuntosQueEsvaziam(new long[] { 1, 2, 9 }, alvo.Id);

            Assert.Same(sozinha, Assert.Single(vazios));
            Assert.DoesNotContain(dupla, vazios);

            dados.AdicionarParedes(alvo, new long[] { 1, 2 });
            Assert.DoesNotContain(sozinha, dados.Conjuntos);
            Assert.Equal(new long[] { 3 }, dupla.Paredes);
        }

        [Fact]
        public void Perdeu_a_referencia_so_o_conjunto_com_elevacao_cuja_referencia_saiu()
        {
            var dados = new DadosDasElevacoes();
            var comElevacao = dados.Criar(1, new long[] { 2 }, elevacao: 90);
            var semElevacao = dados.Criar(5, new long[0]);
            var soConexao = dados.Criar(7, new long[] { 8 }, elevacao: 91);

            var perderam = dados.QuePerderamAReferencia(new long[] { 1, 5, 8 });

            Assert.Same(comElevacao, Assert.Single(perderam));
            Assert.DoesNotContain(semElevacao, perderam);
            Assert.DoesNotContain(soConexao, perderam);
        }

        [Fact]
        public void Detalhe_de_conjunto_sai_dele_e_desmarcar_funciona()
        {
            var dados = new DadosDasElevacoes();
            var conjunto = dados.Criar(1, Array.Empty<long>(), elevacao: 50);

            Assert.Equal(2, dados.MarcarComoDetalhe(new long[] { 60, 60, 50 }));
            Assert.True(dados.MarcadaComoDetalhe(60));
            Assert.True(dados.MarcadaComoDetalhe(50));
            Assert.Null(conjunto.Elevacao);
            dados.MarcarComoDetalhe(new long[] { 50 }, detalhe: false);
            Assert.Equal(0, dados.MarcarComoDetalhe(new long[] { 60 }));

            Assert.Equal(1, dados.MarcarComoDetalhe(new long[] { 60, 70 }, detalhe: false));
            Assert.Empty(dados.Detalhes);
        }

        [Fact]
        public void Elevacao_apagada_sai_do_conjunto_dos_detalhes_e_da_conferencia()
        {
            var dados = new DadosDasElevacoes();
            dados.Criar(1, Array.Empty<long>(), elevacao: 50);
            dados.MarcarComoDetalhe(new long[] { 60 });
            dados.Conferir(new long[] { 70 });

            dados.EsquecerElevacao(50);
            dados.EsquecerElevacao(60);
            dados.EsquecerElevacao(70);

            Assert.Empty(dados.Conjuntos);
            Assert.Empty(dados.Detalhes);
            Assert.Empty(dados.Conferidas);
        }

        [Fact]
        public void Conferir_como_detalhe_marca_as_sem_regra_e_so_confere_as_do_nome()
        {
            var dados = new DadosDasElevacoes();

            Assert.Equal(2, dados.ConferirComoDetalhe(new[] { (10L, "Detalhe shaft"), (20L, "Elevação 3"), (20L, "Elevação 3") }));

            Assert.False(dados.MarcadaComoDetalhe(10));
            Assert.False(dados.PrecisaConferir(10));
            Assert.True(dados.MarcadaComoDetalhe(20));
            Assert.False(dados.PrecisaConferir(20));
        }

        [Fact]
        public void Regras_limpas_tiram_espacos_das_pontas_e_as_vazias()
        {
            Assert.Equal(new[] { "detalhe", "DET 02" }, RegrasDeDetalhePeloNome.Limpas(new[] { " detalhe ", "  ", "DET 02" }));
        }

        [Fact]
        public void Conferir_deixa_de_lado_detalhes_e_as_ja_conferidas()
        {
            var dados = new DadosDasElevacoes();
            dados.MarcarComoDetalhe(new long[] { 60 });

            Assert.True(dados.PrecisaConferir(70));
            Assert.False(dados.PrecisaConferir(60));
            Assert.Equal(2, dados.Conferir(new long[] { 60, 70, 71, 70 }));
            Assert.Equal(0, dados.Conferir(new long[] { 70, 71 }));
            Assert.False(dados.PrecisaConferir(71));
        }

        [Fact]
        public void Desmarcar_detalhe_confere_e_marcar_tira_da_conferencia()
        {
            var dados = new DadosDasElevacoes();
            dados.Conferir(new long[] { 60 });

            dados.MarcarComoDetalhe(new long[] { 60 });
            Assert.DoesNotContain(60, dados.Conferidas);

            dados.MarcarComoDetalhe(new long[] { 60 }, detalhe: false);
            Assert.False(dados.PrecisaConferir(60));
        }

        [Fact]
        public void Elevacao_de_conjunto_desfeito_ja_fica_conferida()
        {
            var dados = new DadosDasElevacoes();
            var removido = dados.Criar(1, Array.Empty<long>(), elevacao: 50);
            dados.Criar(2, Array.Empty<long>(), elevacao: 51);

            dados.Remover(removido);
            dados.Criar(3, new long[] { 2 });

            Assert.False(dados.PrecisaConferir(50));
            Assert.False(dados.PrecisaConferir(51));
        }

        [Fact]
        public void Vincular_um_detalhe_a_um_conjunto_tira_a_marca()
        {
            var dados = new DadosDasElevacoes();
            dados.MarcarComoDetalhe(new long[] { 60, 61 });

            dados.Criar(1, Array.Empty<long>(), elevacao: 60);
            dados.Vincular(dados.Criar(2, Array.Empty<long>()), 61);

            Assert.Empty(dados.Detalhes);
        }

        [Fact]
        public void Adicionar_paredes_tira_dos_outros_conjuntos()
        {
            var dados = new DadosDasElevacoes();
            var outro = dados.Criar(8, new long[] { 9 });
            var conjunto = dados.Criar(1, Array.Empty<long>());

            dados.AdicionarParedes(conjunto, new long[] { 9, 9 });

            Assert.Equal(new long[] { 1, 9 }, conjunto.Paredes);
            Assert.Equal(new long[] { 8 }, outro.Paredes);
        }
    }

    public class AlinhamentoDeParedesTests
    {
        private static readonly Vetor2 A = new(0, 0);
        private static readonly Vetor2 B = new(300, 0);

        [Fact]
        public void Parede_na_mesma_reta_esta_alinhada_mesmo_ao_contrario()
        {
            Assert.Null(AlinhamentoDeParedes.Motivo(A, B, new Vetor2(700, 0), new Vetor2(400, 0)));
        }

        [Fact]
        public void Espessuras_diferentes_alinhadas_pela_face_ainda_contam()
        {
            // 14 e 19 alinhadas pela face: eixos a 2,5 cm.
            Assert.Null(AlinhamentoDeParedes.Motivo(A, B, new Vetor2(320, 2.5), new Vetor2(600, 2.5)));
        }

        [Fact]
        public void Parede_paralela_afastada_nao_esta_alinhada()
        {
            Assert.Contains("cm da reta", AlinhamentoDeParedes.Motivo(A, B, new Vetor2(0, 100), new Vetor2(300, 100)));
        }

        [Fact]
        public void Parede_perpendicular_nao_esta_alinhada()
        {
            Assert.Equal("não é paralela à referência", AlinhamentoDeParedes.Motivo(A, B, new Vetor2(300, 0), new Vetor2(300, 200)));
        }

        [Fact]
        public void Trecho_cobre_todas_as_paredes_ao_longo_da_referencia()
        {
            var (inicio, fim) = AlinhamentoDeParedes.TrechoAoLongoDaReferencia(A, B, new[]
            {
                (new Vetor2(-150, 0), new Vetor2(-10, 0)),
                (new Vetor2(320, 0), new Vetor2(800, 0)),
            });

            Assert.Equal(-150, inicio, 6);
            Assert.Equal(800, fim, 6);
        }
    }

    public class PrefixosTests
    {
        [Theory]
        [InlineData("Parede Estrutural 14", "PAR")]
        [InlineData("Platibanda Estrutural 14", "PLAT")]
        [InlineData("PLATIBANDA 19", "PLAT")]
        [InlineData("Vedação 9", "PAR")]
        public void Prefixo_de_fabrica_pelo_nome_do_tipo(string tipo, string esperado)
        {
            Assert.Equal(esperado, new DadosDasElevacoes().PrefixoDoTipo(tipo));
        }

        [Fact]
        public void Prefixo_escolhido_vence_o_de_fabrica_e_vazio_volta_ao_de_fabrica()
        {
            var dados = new DadosDasElevacoes { Prefixos = { ["Parede Estrutural 14"] = " PE ", ["Platibanda Estrutural 14"] = "" } };

            Assert.Equal("PE", dados.PrefixoDoTipo("Parede Estrutural 14"));
            Assert.Equal("PLAT", dados.PrefixoDoTipo("Platibanda Estrutural 14"));
        }
    }

    public class RenumeracaoDeElevacoesTests
    {
        [Fact]
        public void Cada_prefixo_conta_do_um()
        {
            var nomes = RenumeracaoDeElevacoes.Numerar(new[]
            {
                new ElevacaoARenumerar(1, "PAR", 0, 10, 0, Horizontal: true),
                new ElevacaoARenumerar(2, "PLAT", 0, 10, 0, Horizontal: true),
                new ElevacaoARenumerar(3, "PAR", 0, 5, 0, Horizontal: true),
                new ElevacaoARenumerar(4, "PLAT", 0, 5, 0, Horizontal: true),
            }).ToDictionary(item => item.Id, item => item.Nome);

            Assert.Equal("PAR1", nomes[1]);
            Assert.Equal("PAR2", nomes[3]);
            Assert.Equal("PLAT1", nomes[2]);
            Assert.Equal("PLAT2", nomes[4]);
        }

        [Fact]
        public void Horizontais_de_cima_para_baixo_e_depois_verticais_da_esquerda_para_a_direita()
        {
            var nomes = RenumeracaoDeElevacoes.Numerar(new[]
            {
                new ElevacaoARenumerar(10, "PAR", 20, 0, 0, Horizontal: false),
                new ElevacaoARenumerar(11, "PAR", 5, 0, 0, Horizontal: false),
                new ElevacaoARenumerar(12, "PAR", 8, 3, 0, Horizontal: true),
                new ElevacaoARenumerar(13, "PAR", 1, 3, 0, Horizontal: true),
                new ElevacaoARenumerar(14, "PAR", 9, 9, 0, Horizontal: true),
            });

            Assert.Equal(new long[] { 14, 13, 12, 11, 10 }, nomes.Select(item => item.Id));
            Assert.Equal(new[] { "PAR1", "PAR2", "PAR3", "PAR4", "PAR5" }, nomes.Select(item => item.Nome));
        }

        [Fact]
        public void Coordenadas_quase_iguais_ficam_na_mesma_fileira_e_o_pavimento_de_baixo_vem_antes()
        {
            var nomes = RenumeracaoDeElevacoes.Numerar(new[]
            {
                new ElevacaoARenumerar(1, "PAR", 4, 10.02, 3, Horizontal: true),
                new ElevacaoARenumerar(2, "PAR", 2, 9.98, 0, Horizontal: true),
                new ElevacaoARenumerar(3, "PAR", 4, 10.0, 0, Horizontal: true),
            });

            Assert.Equal(new long[] { 2, 3, 1 }, nomes.Select(item => item.Id));
        }
    }

    public class RegrasDeDetalhePeloNomeTests
    {
        [Theory]
        [InlineData("01 detalhe", true)]
        [InlineData("Detalhe de reforços", true)]
        [InlineData("DETALHE 3", true)]
        [InlineData("Detalhé 3", false)]
        [InlineData("PAR12", false)]
        [InlineData("", false)]
        public void Nome_com_o_texto_da_regra_e_detalhe_sem_diferenca_de_maiusculas(string nome, bool detalhe)
        {
            Assert.Equal(detalhe, new DadosDasElevacoes().DetalhePeloNome(nome));
        }

        [Fact]
        public void Regras_do_usuario_valem_e_a_de_fabrica_pode_sair()
        {
            var dados = new DadosDasElevacoes { RegrasDeDetalhe = new List<string> { "det" } };

            Assert.True(dados.DetalhePeloNome("DET-02"));
            Assert.True(dados.DetalhePeloNome("Detalhe 1"));
            dados.RegrasDeDetalhe.Clear();
            Assert.False(dados.DetalhePeloNome("Detalhe 1"));
        }

        [Fact]
        public void Detalhe_pelo_nome_ainda_precisa_de_conferencia_e_o_marcado_nao()
        {
            var dados = new DadosDasElevacoes();
            dados.MarcarComoDetalhe(new long[] { 2 });

            Assert.True(dados.EhDetalhe(1, "Detalhe 1"));
            Assert.True(dados.PrecisaConferir(1));
            Assert.False(dados.PrecisaConferir(2));
            Assert.False(dados.EhDetalhe(3, "PAR3"));
        }

        [Theory]
        [InlineData(new[] { "detalhe", " Detalhe " }, "duas vezes")]
        [InlineData(new[] { "det", "  " }, "precisa de um texto")]
        public void Problema_das_regras(string[] regras, string esperado)
        {
            Assert.Contains(esperado, RegrasDeDetalhePeloNome.Problema(regras));
        }

        [Fact]
        public void Sem_regras_nao_e_problema()
        {
            Assert.Null(RegrasDeDetalhePeloNome.Problema(Array.Empty<string>()));
        }
    }

    public class EtapasDasElevacoesTests
    {
        private static PendenciasDasElevacoes Pendencias(int quebrados = 0, int vinculaveis = 0, int semVinculo = 0, int faltam = 0, int naoConferidas = 0) =>
            new(quebrados, vinculaveis, semVinculo, faltam, naoConferidas);

        [Fact]
        public void Detalhe_com_nome_fora_das_regras_trava_as_etapas()
        {
            var pendencias = new PendenciasDasElevacoes(0, 1, 1, 1, NaoConferidas: 0, DetalhesForaDasRegras: 2);

            Assert.Contains("nome fora das regras", EtapasDasElevacoes.BloqueioDeVincular(pendencias));
            Assert.Contains("nome fora das regras", EtapasDasElevacoes.BloqueioDeRenumerar(pendencias));
        }

        [Fact]
        public void Filtro_desatualizado_quando_as_regras_mudam()
        {
            var dados = new DadosDasElevacoes { RegrasNoFiltro = new List<string> { "detalhe" } };
            Assert.False(dados.FiltroDesatualizado());

            dados.RegrasDeDetalhe.Add(" det ");
            Assert.True(dados.FiltroDesatualizado());
            dados.RegrasNoFiltro = new List<string> { "detalhe", "det" };
            Assert.False(dados.FiltroDesatualizado());
        }

        [Fact]
        public void Elevacao_nova_nao_conferida_trava_todas_as_etapas()
        {
            var pendencias = Pendencias(quebrados: 1, vinculaveis: 1, semVinculo: 1, naoConferidas: 1);

            Assert.Contains("Confira antes", EtapasDasElevacoes.BloqueioDeVincular(pendencias));
            Assert.Contains("Confira antes", EtapasDasElevacoes.BloqueioDeCriarTodas(pendencias));
            Assert.Contains("Confira antes", EtapasDasElevacoes.BloqueioDeRenumerar(pendencias));
        }

        [Fact]
        public void Vincular_espera_a_limpeza()
        {
            Assert.Contains("Limpe antes", EtapasDasElevacoes.BloqueioDeVincular(Pendencias(quebrados: 1)));
            Assert.Null(EtapasDasElevacoes.BloqueioDeVincular(Pendencias(vinculaveis: 3, semVinculo: 3)));
        }

        [Theory]
        [InlineData(1, 2, "Limpe antes")]
        [InlineData(0, 2, "Vincule antes: 2")]
        public void Criar_todas_espera_limpar_e_vincular_para_nao_duplicar(int quebrados, int vinculaveis, string esperado)
        {
            Assert.Contains(esperado, EtapasDasElevacoes.BloqueioDeCriarTodas(Pendencias(quebrados, vinculaveis, vinculaveis)));
        }

        [Fact]
        public void Criar_todas_nao_espera_elevacao_sem_parede_sugerida()
        {
            Assert.Null(EtapasDasElevacoes.BloqueioDeCriarTodas(Pendencias(semVinculo: 2, faltam: 4)));
        }

        [Theory]
        [InlineData(1, 0, 0, 0, "Limpe antes")]
        [InlineData(0, 1, 1, 3, "Vincule antes")]
        [InlineData(0, 0, 0, 5, "Crie antes as 5")]
        [InlineData(0, 0, 2, 0, "2 elevação(ões) sem parede")]
        public void Renumerar_espera_tudo_resolvido_nessa_ordem(int quebrados, int vinculaveis, int semVinculo, int faltam, string esperado)
        {
            Assert.Contains(esperado, EtapasDasElevacoes.BloqueioDeRenumerar(Pendencias(quebrados, vinculaveis, semVinculo, faltam)));
        }

        [Fact]
        public void Renumerar_livre_sem_pendencias()
        {
            Assert.Null(EtapasDasElevacoes.BloqueioDeRenumerar(Pendencias()));
        }
    }

    public class CategoriasDeParedeTests
    {
        [Fact]
        public void De_fabrica_inclui_estrutural_e_deixa_vedacao_de_fora()
        {
            var dados = new DadosDasElevacoes();

            Assert.True(dados.Inclui("Estrutural"));
            Assert.False(dados.Inclui("Vedação"));
            Assert.Equal("vedacao", dados.CategoriaDoComentario("Vedação")!.Id);
            Assert.All(dados.Categorias, categoria => Assert.True(categoria.Padrao));
        }

        [Theory]
        [InlineData("estrutural")]
        [InlineData("  ESTRUTURAL ")]
        [InlineData("Estrutural")]
        public void Compara_sem_maiusculas_e_espacos_nas_pontas(string comentario) =>
            Assert.True(new DadosDasElevacoes().Inclui(comentario));

        [Fact]
        public void Compara_sem_acentos()
        {
            Assert.Equal("vedacao", new DadosDasElevacoes().CategoriaDoComentario("vedacao")!.Id);
            Assert.Equal("vedacao", new DadosDasElevacoes().CategoriaDoComentario("VEDAÇÃO")!.Id);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("Bloco")]
        [InlineData("Estrutural 14")]
        public void Comentario_sem_categoria_fica_de_fora(string? comentario)
        {
            var dados = new DadosDasElevacoes();

            Assert.Null(dados.CategoriaDoComentario(comentario));
            Assert.False(dados.Inclui(comentario));
        }

        [Fact]
        public void Categoria_criada_entra_so_se_incluida()
        {
            var dados = new DadosDasElevacoes();
            var arrimo = new CategoriaDeParede { Nome = "Arrimo", Comentario = "Arrimo" };
            dados.Categorias.Add(arrimo);

            Assert.False(arrimo.Padrao);
            Assert.False(dados.Inclui("arrimo"));
            arrimo.Incluir = true;
            Assert.True(dados.Inclui("arrimo"));
        }

        [Fact]
        public void Valida_a_lista()
        {
            var boa = CategoriasDeParede.DeFabrica();
            Assert.Null(CategoriasDeParede.Problema(boa));

            Assert.NotNull(CategoriasDeParede.Problema(boa.Where(categoria => categoria.Id != CategoriasDeParede.IdVedacao).ToList()));
            Assert.NotNull(CategoriasDeParede.Problema(boa.Append(new CategoriaDeParede { Nome = " ", Comentario = "Muro" }).ToList()));
            Assert.NotNull(CategoriasDeParede.Problema(boa.Append(new CategoriaDeParede { Nome = "Muro", Comentario = "" }).ToList()));
            Assert.NotNull(CategoriasDeParede.Problema(boa.Append(new CategoriaDeParede { Nome = "estrutural", Comentario = "Muro" }).ToList()));
            Assert.NotNull(CategoriasDeParede.Problema(boa.Append(new CategoriaDeParede { Nome = "Muro", Comentario = "vedacao" }).ToList()));
            Assert.Null(CategoriasDeParede.Problema(boa.Append(new CategoriaDeParede { Nome = "Muro", Comentario = "Muro" }).ToList()));
        }
    }

    public class InferenciaDeParedeTests
    {
        // Elevação como o plugin cria para uma parede de 14 cm e 300 cm: crop no comprimento e na altura, fundo 14,5 cm,
        // plano da vista 0,25 cm antes da face.
        private static readonly RecorteDaVista DoPlugin = new(0, 300, 0, 280, 14.5);

        private static CandidataAParede Parede(long id, double faceDaFrente, double xMin = 0, double xMax = 300,
            double yMin = 0, double yMax = 280, double espessura = 14, bool faceVoltada = true) =>
            new(id, xMin, xMax, yMin, yMax, faceDaFrente + espessura / 2, espessura, faceVoltada);

        [Fact]
        public void Elevacao_do_plugin_acha_a_sua_parede_e_nao_a_paralela_logo_atras()
        {
            var escolhida = InferenciaDeParede.Escolher(DoPlugin, new[] { Parede(2, faceDaFrente: 16.25), Parede(1, faceDaFrente: 0.25) });

            Assert.Equal(1, escolhida);
        }

        [Fact]
        public void Elevacao_longe_de_qualquer_parede_nao_acha_nenhuma()
        {
            var longe = new RecorteDaVista(0, 300, 0, 280, 3000);

            Assert.Null(InferenciaDeParede.Escolher(longe, new[] { Parede(1, faceDaFrente: 20) }));
            Assert.Equal(1, InferenciaDeParede.Escolher(longe, new[] { Parede(1, faceDaFrente: 3) }));
        }

        [Theory]
        [InlineData(0.25, false)]
        [InlineData(0.30, false)]
        [InlineData(0.31, true)]
        [InlineData(3, true)]
        [InlineData(-0.5, true)]
        public void Afastamento_alem_de_0_30_cm_fica_com_aviso(double afastamento, bool suspeito)
        {
            Assert.Equal(suspeito, InferenciaDeParede.AfastamentoSuspeito(afastamento));
        }

        [Fact]
        public void A_inteira_ganha_da_que_passa_do_crop()
        {
            var comprida = Parede(1, 0.25, xMin: -200, xMax: 500);
            var curta = Parede(2, 3, xMin: 20, xMax: 280);

            Assert.Equal(2, InferenciaDeParede.Escolher(new RecorteDaVista(0, 300, 0, 280, 30), new[] { comprida, curta }));
        }

        [Fact]
        public void Duas_inteiras_ganha_a_da_frente()
        {
            var funda = new RecorteDaVista(0, 300, 0, 280, 80);

            Assert.Equal(2, InferenciaDeParede.Escolher(funda, new[] { Parede(1, faceDaFrente: 40), Parede(2, faceDaFrente: 5) }));
        }

        [Fact]
        public void Parede_de_outro_pavimento_fica_de_fora()
        {
            var deCima = Parede(1, 0.25, yMin: 290, yMax: 570);

            Assert.Null(InferenciaDeParede.Escolher(DoPlugin, new[] { deCima }));
        }

        [Fact]
        public void Empate_vai_para_a_de_face_interna_voltada_para_a_vista()
        {
            var deCostas = Parede(1, 0.25, faceVoltada: false);
            var deFrente = Parede(2, 0.25, faceVoltada: true);

            Assert.Equal(2, InferenciaDeParede.Escolher(DoPlugin, new[] { deCostas, deFrente }));
        }

        [Fact]
        public void Parede_atras_do_plano_ou_alem_do_fundo_nao_aparece()
        {
            Assert.Equal(0, InferenciaDeParede.FracaoVisivel(DoPlugin, Parede(1, faceDaFrente: -20)));
            Assert.Equal(0, InferenciaDeParede.FracaoVisivel(DoPlugin, Parede(2, faceDaFrente: 20)));
            Assert.Equal(1, InferenciaDeParede.FracaoVisivel(DoPlugin, Parede(3, faceDaFrente: 0.25)));
        }
    }

    public class EnquadramentoDoCropTests
    {
        [Fact]
        public void Enquadra_todos_os_pontos_com_as_margens()
        {
            var retangulo = EnquadramentoDoCrop.Enquadrar(
                new[] { (0.0, 0.0), (5.0, 3.0), (-2.0, 1.0) }, margemLateral: 1, margemSuperior: 2, margemInferior: 0.5);

            Assert.Equal(new RetanguloDaVista(-3, -0.5, 6, 5), retangulo);
        }

        [Fact]
        public void Sem_pontos_nao_ha_retangulo()
        {
            Assert.Null(EnquadramentoDoCrop.Enquadrar(Array.Empty<(double, double)>(), 1, 1, 1));
        }

        [Fact]
        public void Margem_negativa_vira_zero()
        {
            var retangulo = EnquadramentoDoCrop.Enquadrar(new[] { (1.0, 1.0), (2.0, 2.0) }, -5, -5, -5);

            Assert.Equal(new RetanguloDaVista(1, 1, 2, 2), retangulo);
        }
    }
}
