using System;
using JFSForge.Core.Seguranca;

namespace JFSForge.Core.Tests.Seguranca
{
    public class RegistroControleTests
    {
        private static readonly DateTime Instalado = new(2026, 1, 10, 8, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime Vista = new(2026, 11, 20, 14, 30, 0, DateTimeKind.Utc);

        [Fact]
        public void Serializar_e_desserializar_preserva_as_datas_em_utc()
        {
            var original = new RegistroControle(Instalado, Vista);

            var lido = RegistroControle.TentarDesserializar(original.Serializar());

            Assert.NotNull(lido);
            Assert.Equal(Instalado, lido!.InstaladoEmUtc);
            Assert.Equal(Vista, lido.UltimaDataVistaUtc);
            Assert.Equal(DateTimeKind.Utc, lido.InstaladoEmUtc.Kind);
            Assert.Equal(DateTimeKind.Utc, lido.UltimaDataVistaUtc.Kind);
        }

        [Fact]
        public void Construtor_converte_horario_local_para_utc()
        {
            var local = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Local);

            var registro = new RegistroControle(local, local);

            Assert.Equal(DateTimeKind.Utc, registro.InstaladoEmUtc.Kind);
            Assert.Equal(local.ToUniversalTime(), registro.InstaladoEmUtc);
        }

        [Fact]
        public void Construtor_trata_data_sem_kind_como_utc()
        {
            var semKind = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Unspecified);

            var registro = new RegistroControle(semKind, semKind);

            Assert.Equal(DateTimeKind.Utc, registro.UltimaDataVistaUtc.Kind);
            Assert.Equal(semKind.Ticks, registro.UltimaDataVistaUtc.Ticks);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("texto qualquer")]
        [InlineData("v1|datainvalida|2026-01-01T00:00:00.0000000Z")]
        [InlineData("v2|2026-01-01T00:00:00.0000000Z|2026-01-02T00:00:00.0000000Z")]
        [InlineData("v2|datainvalida|2026-01-02T00:00:00.0000000Z|arquivo")]
        [InlineData("v3|2026-01-01T00:00:00.0000000Z|2026-01-02T00:00:00.0000000Z|arquivo")]
        [InlineData("v1|2026-01-01T00:00:00.0000000Z")]
        public void TentarDesserializar_retorna_null_para_conteudo_invalido(string? conteudo)
        {
            Assert.Null(RegistroControle.TentarDesserializar(conteudo));
        }

        [Fact]
        public void V2_preserva_o_manifesto_de_participantes()
        {
            var original = new RegistroControle(Instalado, Vista, new[] { "registro", "arquivo", "discreto" });

            var serializado = original.Serializar();
            var lido = RegistroControle.TentarDesserializar(serializado);

            Assert.StartsWith("v2|", serializado);
            Assert.NotNull(lido);
            Assert.Equal(original, lido);
            Assert.Equal(new[] { "arquivo", "discreto", "registro" }, lido!.Participantes); // ordenado
        }

        [Fact]
        public void Sem_manifesto_serializa_em_v1_e_volta_sem_manifesto()
        {
            var original = new RegistroControle(Instalado, Vista);

            var serializado = original.Serializar();
            var lido = RegistroControle.TentarDesserializar(serializado);

            Assert.StartsWith("v1|", serializado);
            Assert.Null(lido!.Participantes);
            Assert.Equal(original, lido);
        }

        [Fact]
        public void V1_gravado_pela_versao_antiga_continua_sendo_lido()
        {
            var lido = RegistroControle.TentarDesserializar(
                "v1|2026-01-10T08:00:00.0000000Z|2026-11-20T14:30:00.0000000Z");

            Assert.NotNull(lido);
            Assert.Equal(Instalado, lido!.InstaladoEmUtc);
            Assert.Null(lido.Participantes);
        }

        [Fact]
        public void Manifesto_vazio_e_valido_e_diferente_de_desconhecido()
        {
            var vazio = new RegistroControle(Instalado, Vista, Array.Empty<string>());

            var lido = RegistroControle.TentarDesserializar(vazio.Serializar());

            Assert.NotNull(lido!.Participantes);
            Assert.Empty(lido.Participantes!);
            Assert.NotEqual(new RegistroControle(Instalado, Vista), lido);
        }

        [Fact]
        public void Manifesto_ignora_vazios_e_repetidos()
        {
            var r = new RegistroControle(Instalado, Vista, new[] { "arquivo", " ", "arquivo", "registro" });

            Assert.Equal(new[] { "arquivo", "registro" }, r.Participantes);
        }

        [Theory]
        [InlineData("com|barra")]
        [InlineData("com,virgula")]
        public void Nome_de_armazem_com_separador_e_rejeitado(string nome)
        {
            Assert.Throws<ArgumentException>(() => new RegistroControle(Instalado, Vista, new[] { nome }));
        }

        [Fact]
        public void ComParticipantes_troca_so_o_manifesto()
        {
            var r = new RegistroControle(Instalado, Vista).ComParticipantes(new[] { "arquivo" });

            Assert.Equal(Instalado, r.InstaladoEmUtc);
            Assert.Equal(Vista, r.UltimaDataVistaUtc);
            Assert.Equal(new[] { "arquivo" }, r.Participantes);
        }
    }
}
