using JFSForge.Core.Seguranca;

namespace JFSForge.Core.Tests.Seguranca
{
    public class ImpressaoDaMaquinaTests
    {
        [Fact]
        public void Mesmos_componentes_dao_a_mesma_impressao()
        {
            var a = ImpressaoDaMaquina.Calcular("machine-guid-123", "A1B2C3D4");
            var b = ImpressaoDaMaquina.Calcular("machine-guid-123", "A1B2C3D4");

            Assert.Equal(a, b);
            Assert.NotEqual(string.Empty, a);
        }

        [Fact]
        public void Componentes_diferentes_dao_impressoes_diferentes()
        {
            var a = ImpressaoDaMaquina.Calcular("machine-guid-123", "A1B2C3D4");
            var b = ImpressaoDaMaquina.Calcular("machine-guid-999", "A1B2C3D4");

            Assert.NotEqual(a, b);
        }

        [Fact]
        public void Normaliza_espacos_e_caixa()
        {
            var a = ImpressaoDaMaquina.Calcular("abc", "a1b2");
            var b = ImpressaoDaMaquina.Calcular("  ABC ", "A1B2");

            Assert.Equal(a, b);
        }

        [Fact]
        public void Componentes_vazios_sao_ignorados()
        {
            var comVazios = ImpressaoDaMaquina.Calcular("abc", "", "   ", null, "def");
            var semVazios = ImpressaoDaMaquina.Calcular("abc", "def");

            Assert.Equal(semVazios, comVazios);
        }

        [Fact]
        public void A_ordem_dos_componentes_importa()
        {
            var ab = ImpressaoDaMaquina.Calcular("abc", "def");
            var ba = ImpressaoDaMaquina.Calcular("def", "abc");

            Assert.NotEqual(ab, ba);
        }

        [Fact]
        public void Sem_componentes_devolve_vazio()
        {
            Assert.Equal(string.Empty, ImpressaoDaMaquina.Calcular());
            Assert.Equal(string.Empty, ImpressaoDaMaquina.Calcular("", null, "  "));
        }

        [Fact]
        public void Impressao_e_hex_de_64_caracteres()
        {
            var impressao = ImpressaoDaMaquina.Calcular("qualquer-coisa");

            Assert.Equal(64, impressao.Length); // SHA-256 em hex
            Assert.All(impressao, c => Assert.True(c is >= '0' and <= '9' or >= 'a' and <= 'f'));
        }
    }
}
