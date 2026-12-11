using System;
using JFSForge.Core.Seguranca;

namespace JFSForge.Core.Tests.Seguranca
{
    public class DetectorDeRelogioTests
    {
        private static readonly DateTime T = new(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);

        [Fact]
        public void Piso_ignora_nulos_e_devolve_o_maior()
        {
            var piso = DetectorDeRelogio.Piso(null, T, null, T.AddDays(3), T.AddDays(-1));

            Assert.Equal(T.AddDays(3), piso);
        }

        [Fact]
        public void Piso_sem_ancoras_e_null()
        {
            Assert.Null(DetectorDeRelogio.Piso());
            Assert.Null(DetectorDeRelogio.Piso(null, null));
        }

        [Fact]
        public void Sem_piso_nunca_acusa_atraso()
        {
            Assert.False(DetectorDeRelogio.RelogioAtrasado(T, null));
        }

        [Fact]
        public void Agora_depois_do_piso_nao_e_atraso()
        {
            Assert.False(DetectorDeRelogio.RelogioAtrasado(T.AddDays(1), T));
        }

        [Fact]
        public void Agora_bem_antes_do_piso_e_atraso()
        {
            Assert.True(DetectorDeRelogio.RelogioAtrasado(T.AddDays(-2), T));
        }

        [Fact]
        public void Desvio_pequeno_para_tras_dentro_da_tolerancia_nao_acusa()
        {
            var agora = T - TimeSpan.FromMinutes(3); // < tolerância padrão (5 min)

            Assert.False(DetectorDeRelogio.RelogioAtrasado(agora, T));
        }

        [Fact]
        public void Logo_alem_da_tolerancia_acusa()
        {
            var agora = T - TimeSpan.FromMinutes(6); // > tolerância padrão (5 min)

            Assert.True(DetectorDeRelogio.RelogioAtrasado(agora, T));
        }

        [Fact]
        public void Tolerancia_customizada_e_respeitada()
        {
            var agora = T - TimeSpan.FromHours(2);

            Assert.False(DetectorDeRelogio.RelogioAtrasado(agora, T, TimeSpan.FromHours(3)));
            Assert.True(DetectorDeRelogio.RelogioAtrasado(agora, T, TimeSpan.FromMinutes(30)));
        }

        // ---- Duas fontes, cada uma com a sua folga (ParametrosDeRelogio.Padrao: âncora 2 h, piso 48 h) ----

        private static readonly ParametrosDeRelogio P = ParametrosDeRelogio.Padrao;

        [Fact]
        public void Padrao_tem_os_valores_documentados()
        {
            Assert.Equal(TimeSpan.FromHours(2), P.ToleranciaAncora);
            Assert.Equal(TimeSpan.FromHours(48), P.ToleranciaPisoSistema);
            Assert.Equal(TimeSpan.FromDays(30), P.TetoFuturo);
        }

        [Fact]
        public void Relogio_acertado_que_estava_adiantado_1h_nao_bloqueia()
        {
            // O plugin gravou "última vista" com o relógio 1 h adiantado; depois o Windows acertou.
            Assert.False(DetectorDeRelogio.RelogioAtrasado(T, ancora: T.AddHours(1), pisoSistema: null, P));
        }

        [Fact]
        public void Atraso_de_dias_contra_a_ancora_bloqueia()
        {
            Assert.True(DetectorDeRelogio.RelogioAtrasado(T.AddDays(-3), ancora: T, pisoSistema: null, P));
        }

        [Fact]
        public void Arquivo_do_sistema_1_dia_no_futuro_nao_bloqueia()
        {
            // Fonte não autenticada: um arquivo mal datado não pode travar cliente legítimo.
            Assert.False(DetectorDeRelogio.RelogioAtrasado(T, ancora: null, pisoSistema: T.AddDays(1), P));
        }

        [Fact]
        public void Piso_do_sistema_dias_a_frente_bloqueia()
        {
            // O golpe real: voltar o relógio uma semana, com %TEMP% cheio de arquivos de "hoje de verdade".
            Assert.True(DetectorDeRelogio.RelogioAtrasado(T.AddDays(-7), ancora: null, pisoSistema: T, P));
        }

        [Fact]
        public void Sem_ancoras_nao_bloqueia()
        {
            Assert.False(DetectorDeRelogio.RelogioAtrasado(T, null, null, P));
        }

        [Fact]
        public void Data_util_para_piso_respeita_o_teto_de_futuro()
        {
            Assert.True(DetectorDeRelogio.DataUtilParaPiso(T.AddDays(29), T, P));
            Assert.False(DetectorDeRelogio.DataUtilParaPiso(T.AddDays(31), T, P));
            Assert.True(DetectorDeRelogio.DataUtilParaPiso(T.AddDays(-400), T, P));
        }
    }
}
