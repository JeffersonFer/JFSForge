using JFSForge.Core.Elevacoes;
using JFSForge.Core.PrimeiraFiada.Geometria;

namespace JFSForge.Core.Tests.Elevacoes
{
    public class DadosDasElevacoesTests
    {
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

    public class EtapasDasElevacoesTests
    {
        private static PendenciasDasElevacoes Pendencias(int quebrados = 0, int vinculaveis = 0, int semVinculo = 0, int faltam = 0) =>
            new(quebrados, vinculaveis, semVinculo, faltam);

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

        [Fact]
        public void Profundidade_ignora_pontos_atras_da_vista_e_respeita_o_minimo()
        {
            Assert.Equal(1.1, EnquadramentoDoCrop.ProfundidadeDistante(new[] { -4.0, 0.3, 1.0 }, folga: 0.1, minimo: 0.5), 6);
            Assert.Equal(0.5, EnquadramentoDoCrop.ProfundidadeDistante(new[] { -4.0 }, folga: 0.1, minimo: 0.5), 6);
        }
    }
}
