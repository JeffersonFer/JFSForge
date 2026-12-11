using System;
using System.Collections.Generic;
using JFSForge.Core.Seguranca;

namespace JFSForge.Core.Tests.Seguranca
{
    public class AvaliadorDeAcessoTests
    {
        private static Trava Bloqueia(MotivoDeBloqueio motivo, bool ligada = true) =>
            new(ligada, () => ResultadoDaTrava.Bloqueia(motivo, "detalhe"));

        private static Trava Libera(bool ligada = true) => new(ligada, () => ResultadoDaTrava.Ok);

        [Fact]
        public void Licenca_valida_libera_mesmo_com_a_data_vencida()
        {
            var v = AvaliadorDeAcesso.Avaliar(true, () => true, new[] { Bloqueia(MotivoDeBloqueio.DataExpirada) });

            Assert.True(v.Liberado);
            Assert.True(v.PorLicenca);
        }

        [Fact]
        public void Licenca_valida_nem_avalia_as_travas()
        {
            var avaliou = false;
            AvaliadorDeAcesso.Avaliar(true, () => true, new[]
            {
                new Trava(true, () => { avaliou = true; return ResultadoDaTrava.Ok; }),
            });

            Assert.False(avaliou);
        }

        [Fact]
        public void Licenca_nao_e_consultada_quando_nao_e_honrada()
        {
            var consultou = false;
            var v = AvaliadorDeAcesso.Avaliar(false, () => { consultou = true; return true; },
                new[] { Bloqueia(MotivoDeBloqueio.DataExpirada) });

            Assert.False(consultou);
            Assert.False(v.Liberado);
            Assert.Equal(MotivoDeBloqueio.DataExpirada, v.Motivo);
        }

        [Fact]
        public void Licenca_invalida_cai_no_trial()
        {
            var v = AvaliadorDeAcesso.Avaliar(true, () => false, new[] { Bloqueia(MotivoDeBloqueio.RelogioAtrasado) });

            Assert.Equal(MotivoDeBloqueio.RelogioAtrasado, v.Motivo);
            Assert.False(v.PorLicenca);
        }

        [Fact]
        public void Trava_desligada_nao_e_avaliada()
        {
            var avaliou = false;
            var v = AvaliadorDeAcesso.Avaliar(false, () => false, new[]
            {
                new Trava(false, () => { avaliou = true; return ResultadoDaTrava.Bloqueia(MotivoDeBloqueio.CopiaApagada); }),
            });

            Assert.False(avaliou);
            Assert.True(v.Liberado);
            Assert.False(v.PorLicenca);
        }

        [Fact]
        public void A_primeira_trava_ligada_que_bloqueia_decide_e_as_seguintes_nao_rodam()
        {
            var ordem = new List<string>();
            var v = AvaliadorDeAcesso.Avaliar(false, () => false, new[]
            {
                new Trava(true, () => { ordem.Add("data"); return ResultadoDaTrava.Ok; }),
                new Trava(false, () => { ordem.Add("core"); return ResultadoDaTrava.Bloqueia(MotivoDeBloqueio.VerificacaoCore); }),
                new Trava(true, () => { ordem.Add("estado"); return ResultadoDaTrava.Bloqueia(MotivoDeBloqueio.CopiaApagada, "registro"); }),
                new Trava(true, () => { ordem.Add("depois"); return ResultadoDaTrava.Bloqueia(MotivoDeBloqueio.RelogioAtrasado); }),
            });

            Assert.Equal(new[] { "data", "estado" }, ordem);
            Assert.Equal(MotivoDeBloqueio.CopiaApagada, v.Motivo);
            Assert.Equal("registro", v.Detalhe);
        }

        [Fact]
        public void Todas_liberando_e_liberado_pelo_trial()
        {
            var v = AvaliadorDeAcesso.Avaliar(true, () => false, new[] { Libera(), Libera(), Libera(ligada: false) });

            Assert.True(v.Liberado);
            Assert.False(v.PorLicenca);
            Assert.Equal(MotivoDeBloqueio.Nenhum, v.Motivo);
        }

        [Fact]
        public void Sem_travas_e_liberado()
        {
            Assert.True(AvaliadorDeAcesso.Avaliar(false, () => false, Array.Empty<Trava>()).Liberado);
        }

        [Fact]
        public void Erro_numa_trava_nao_bloqueia_e_segue_para_as_proximas()
        {
            var v = AvaliadorDeAcesso.Avaliar(false, () => false, new[]
            {
                new Trava(true, () => throw new InvalidOperationException("bug")),
                Bloqueia(MotivoDeBloqueio.DataExpirada),
            });

            Assert.Equal(MotivoDeBloqueio.DataExpirada, v.Motivo); // o erro não bloqueou; a próxima trava decidiu
        }

        [Fact]
        public void Erro_so_em_trava_e_liberado()
        {
            var v = AvaliadorDeAcesso.Avaliar(false, () => false, new[]
            {
                new Trava(true, () => throw new InvalidOperationException("bug")),
            });

            Assert.True(v.Liberado);
        }

        [Fact]
        public void Erro_ao_ler_a_licenca_cai_no_trial()
        {
            var v = AvaliadorDeAcesso.Avaliar(true, () => throw new InvalidOperationException("bug"),
                new[] { Bloqueia(MotivoDeBloqueio.DataExpirada) });

            Assert.Equal(MotivoDeBloqueio.DataExpirada, v.Motivo);
        }

        [Fact]
        public void Argumentos_nulos_sao_rejeitados()
        {
            Assert.Throws<ArgumentNullException>(() => AvaliadorDeAcesso.Avaliar(false, null!, Array.Empty<Trava>()));
            Assert.Throws<ArgumentNullException>(() => AvaliadorDeAcesso.Avaliar(false, () => false, null!));
        }
    }

    public class CodigoDeSuporteTests
    {
        [Theory]
        [InlineData(MotivoDeBloqueio.DataExpirada, "JF-10")]
        [InlineData(MotivoDeBloqueio.VerificacaoCore, "JF-20")]
        [InlineData(MotivoDeBloqueio.CopiaApagada, "JF-31")]
        [InlineData(MotivoDeBloqueio.RelogioAtrasado, "JF-41")]
        [InlineData(MotivoDeBloqueio.Nenhum, "JF-00")]
        public void Codigos_sao_estaveis(MotivoDeBloqueio motivo, string esperado)
        {
            Assert.Equal(esperado, CodigoDeSuporte.De(motivo));
        }

        [Fact]
        public void Cada_motivo_tem_codigo_unico()
        {
            var vistos = new HashSet<string>();
            foreach (MotivoDeBloqueio m in Enum.GetValues(typeof(MotivoDeBloqueio)))
                Assert.True(vistos.Add(CodigoDeSuporte.De(m)), $"código repetido para {m}");
        }
    }

    public class PoliticaDeSegurancaTests
    {
        [Fact]
        public void Estado_de_controle_so_e_usado_por_redundancia_ou_relogio()
        {
            var nada = PoliticaDeSeguranca.TodasDesligadas;

            Assert.False(nada.UsaEstadoDeControle);
            Assert.True((nada with { Redundancia = true }).UsaEstadoDeControle);
            Assert.True((nada with { Relogio = true }).UsaEstadoDeControle);
            Assert.False((nada with { Protecao = true, Impressao = true, DataFixa = true }).UsaEstadoDeControle);
        }

        [Fact]
        public void Atalhos_ligam_e_desligam_tudo()
        {
            Assert.Equal(PoliticaDeSeguranca.TodasLigadas, new PoliticaDeSeguranca(true, true, true, true, true, true, true, true, true));
            Assert.Equal(PoliticaDeSeguranca.TodasDesligadas, new PoliticaDeSeguranca(false, false, false, false, false, false, false, false, false));
        }
    }
}
