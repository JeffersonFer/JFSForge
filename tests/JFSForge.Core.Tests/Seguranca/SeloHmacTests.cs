using System.Text;
using JFSForge.Core.Seguranca;

namespace JFSForge.Core.Tests.Seguranca
{
    public class SeloHmacTests
    {
        private static readonly byte[] Chave = Encoding.UTF8.GetBytes("chave-de-teste-para-o-hmac-aqui!");
        private static readonly byte[] OutraChave = Encoding.UTF8.GetBytes("uma-chave-bem-diferente-da-outra");

        [Fact]
        public void Selar_e_abrir_devolve_o_conteudo()
        {
            var selado = SeloHmac.Selar("conteudo|com|pipes", Chave);

            Assert.Equal("conteudo|com|pipes", SeloHmac.AbrirVerificado(selado, Chave));
        }

        [Fact]
        public void Conteudo_editado_nao_confere()
        {
            var selado = SeloHmac.Selar("original", Chave);
            var adulterado = selado + "x"; // mexe no conteúdo

            Assert.Null(SeloHmac.AbrirVerificado(adulterado, Chave));
        }

        [Fact]
        public void Chave_diferente_nao_confere()
        {
            var selado = SeloHmac.Selar("original", Chave);

            Assert.Null(SeloHmac.AbrirVerificado(selado, OutraChave));
        }

        [Fact]
        public void Dados_associados_diferentes_nao_conferem()
        {
            var selado = SeloHmac.Selar("original", Chave, dadosAssociados: "PC-A");

            Assert.Equal("original", SeloHmac.AbrirVerificado(selado, Chave, "PC-A"));
            Assert.Null(SeloHmac.AbrirVerificado(selado, Chave, "PC-B"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("semseparador")]
        [InlineData("|conteudo")]          // selo vazio
        [InlineData("hmac|")]              // conteúdo vazio
        [InlineData("naoBase64###|texto")] // selo não é Base64
        public void Estrutura_invalida_devolve_null(string? selado)
        {
            Assert.Null(SeloHmac.AbrirVerificado(selado, Chave));
        }

        [Fact]
        public void EstruturaValida_separa_no_primeiro_pipe()
        {
            var selado = SeloHmac.Selar("a|b|c", Chave);

            Assert.True(SeloHmac.EstruturaValida(selado, out var mac, out var conteudo));
            Assert.Equal("a|b|c", conteudo);
            Assert.DoesNotContain('|', mac); // Base64 nunca tem '|'
        }
    }
}
