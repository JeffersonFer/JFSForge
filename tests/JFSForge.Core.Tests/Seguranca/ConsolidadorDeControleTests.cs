using System;
using JFSForge.Core.Seguranca;

namespace JFSForge.Core.Tests.Seguranca
{
    public class ConsolidadorDeControleTests
    {
        private static readonly DateTime Base = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        private static readonly string[] Todos = { "arquivo", "registro", "discreto" };

        private static RegistroControle Reg(int diaInstalado, int diaVista, params string[]? participantes) =>
            new(Base.AddDays(diaInstalado), Base.AddDays(diaVista), participantes);

        private static LeituraDeArmazem Presente(string armazem, int diaInstalado, int diaVista, params string[]? participantes) =>
            new(armazem, LeituraControle.DePresente(Reg(diaInstalado, diaVista, participantes)));

        private static LeituraDeArmazem PresenteV1(string armazem, int diaInstalado, int diaVista) =>
            new(armazem, LeituraControle.DePresente(new RegistroControle(Base.AddDays(diaInstalado), Base.AddDays(diaVista))));

        private static LeituraDeArmazem Ausente(string armazem) => new(armazem, LeituraControle.Ausente);

        private static LeituraDeArmazem Inacessivel(string armazem) => new(armazem, LeituraControle.Inacessivel);

        [Fact]
        public void Todos_ausentes_e_uma_instalacao_nova()
        {
            var r = ConsolidadorDeControle.Consolidar(new[] { Ausente("arquivo"), Ausente("registro"), Ausente("discreto") });

            Assert.Equal(EstadoRedundancia.InstalacaoNova, r.Estado);
            Assert.Null(r.Consolidado);
        }

        [Fact]
        public void Todos_presentes_e_ok_e_consolida_max_da_vista_e_min_do_instalado()
        {
            var r = ConsolidadorDeControle.Consolidar(new[]
            {
                Presente("arquivo", diaInstalado: 10, diaVista: 100, Todos),
                Presente("registro", diaInstalado: 5, diaVista: 120, Todos),
                Presente("discreto", diaInstalado: 8, diaVista: 90, Todos),
            });

            Assert.Equal(EstadoRedundancia.Ok, r.Estado);
            Assert.Equal(Base.AddDays(5), r.Consolidado!.InstaladoEmUtc);    // mínimo
            Assert.Equal(Base.AddDays(120), r.Consolidado.UltimaDataVistaUtc); // máximo
        }

        [Fact]
        public void Ausente_que_estava_no_manifesto_e_fraude_e_diz_quem_faltou()
        {
            var r = ConsolidadorDeControle.Consolidar(new[]
            {
                Presente("arquivo", 10, 100, Todos),
                Ausente("registro"),
                Presente("discreto", 10, 110, Todos),
            });

            Assert.Equal(EstadoRedundancia.Fraude, r.Estado);
            Assert.Equal(new[] { "registro" }, r.Faltando);
            Assert.Equal(Base.AddDays(110), r.Consolidado!.UltimaDataVistaUtc); // ainda consolida os presentes
        }

        [Fact]
        public void Cenario_do_bug_HKLM_nunca_gravado_sem_admin_nao_e_fraude()
        {
            // Revit sem admin: a chave HKLM nunca pôde ser gravada, então os arquivos registraram só a si mesmos.
            var r = ConsolidadorDeControle.Consolidar(new[]
            {
                Presente("arquivo", 10, 100, "arquivo", "discreto"),
                Ausente("registro"),
                Presente("discreto", 10, 100, "arquivo", "discreto"),
            });

            Assert.Equal(EstadoRedundancia.Ok, r.Estado);
            Assert.Null(r.Faltando);
        }

        [Fact]
        public void Apagar_uma_copia_que_participava_continua_sendo_fraude_mesmo_sem_HKLM()
        {
            var r = ConsolidadorDeControle.Consolidar(new[]
            {
                Presente("arquivo", 10, 100, "arquivo", "discreto"),
                Ausente("registro"),
                Ausente("discreto"),
            });

            Assert.Equal(EstadoRedundancia.Fraude, r.Estado);
            Assert.Equal(new[] { "discreto" }, r.Faltando);
        }

        [Fact]
        public void Manifestos_divergentes_usam_a_intersecao()
        {
            // Uma gravação falhou no meio: "arquivo" ainda lista o registro, "discreto" já não lista.
            var r = ConsolidadorDeControle.Consolidar(new[]
            {
                Presente("arquivo", 10, 100, Todos),
                Ausente("registro"),
                Presente("discreto", 10, 100, "arquivo", "discreto"),
            });

            Assert.Equal(EstadoRedundancia.Ok, r.Estado);
        }

        [Fact]
        public void Copias_v1_sem_manifesto_sao_lenientes()
        {
            // Instalação antiga (antes do manifesto): não dá para saber quem participava → não acusa.
            var r = ConsolidadorDeControle.Consolidar(new[]
            {
                PresenteV1("arquivo", 10, 100),
                Ausente("registro"),
                PresenteV1("discreto", 10, 100),
            });

            Assert.Equal(EstadoRedundancia.Ok, r.Estado);
            Assert.Equal(Base.AddDays(100), r.Consolidado!.UltimaDataVistaUtc);
        }

        [Fact]
        public void Copia_v1_nao_opina_quando_ha_copia_v2()
        {
            var r = ConsolidadorDeControle.Consolidar(new[]
            {
                PresenteV1("arquivo", 10, 100),
                Ausente("registro"),
                Presente("discreto", 10, 100, Todos),
            });

            Assert.Equal(EstadoRedundancia.Fraude, r.Estado);
            Assert.Equal(new[] { "registro" }, r.Faltando);
        }

        [Fact]
        public void Inacessivel_e_ignorado_na_decisao_de_fraude()
        {
            var r = ConsolidadorDeControle.Consolidar(new[]
            {
                Presente("arquivo", 10, 100, Todos),
                Inacessivel("registro"),
                Presente("discreto", 10, 100, Todos),
            });

            Assert.Equal(EstadoRedundancia.Ok, r.Estado);
        }

        [Fact]
        public void Um_presente_e_resto_inacessivel_continua_ok()
        {
            var r = ConsolidadorDeControle.Consolidar(new[]
            {
                Presente("arquivo", 10, 100, Todos),
                Inacessivel("registro"),
                Inacessivel("discreto"),
            });

            Assert.Equal(EstadoRedundancia.Ok, r.Estado);
            Assert.Equal(Base.AddDays(100), r.Consolidado!.UltimaDataVistaUtc);
        }

        [Fact]
        public void Tudo_inacessivel_e_tratado_como_instalacao_nova()
        {
            var r = ConsolidadorDeControle.Consolidar(new[] { Inacessivel("arquivo"), Inacessivel("registro") });

            Assert.Equal(EstadoRedundancia.InstalacaoNova, r.Estado);
        }

        [Fact]
        public void Lista_vazia_e_instalacao_nova()
        {
            var r = ConsolidadorDeControle.Consolidar(Array.Empty<LeituraDeArmazem>());

            Assert.Equal(EstadoRedundancia.InstalacaoNova, r.Estado);
        }

        [Fact]
        public void Consolidado_nao_carrega_manifesto()
        {
            var r = ConsolidadorDeControle.Consolidar(new[] { Presente("arquivo", 1, 2, Todos) });

            Assert.Null(r.Consolidado!.Participantes); // quem regrava decide o manifesto novo
        }
    }
}
