using System;
using JFSForge.Core.Seguranca;

namespace JFSForge.Core.Tests.Seguranca
{
    public class RegistroSeladoTests
    {
        private static readonly RegistroControle Registro = new(
            new DateTime(2026, 1, 10, 8, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 11, 20, 14, 30, 0, DateTimeKind.Utc));

        [Fact]
        public void Round_trip_devolve_valido_com_as_datas()
        {
            var selado = RegistroSelado.Selar(Registro);

            var aberto = RegistroSelado.Abrir(selado);

            Assert.Equal(EstadoAbertura.Valido, aberto.Estado);
            Assert.Equal(Registro.InstaladoEmUtc, aberto.Registro!.InstaladoEmUtc);
            Assert.Equal(Registro.UltimaDataVistaUtc, aberto.Registro.UltimaDataVistaUtc);
        }

        [Fact]
        public void Conteudo_editado_vira_adulterado()
        {
            var selado = RegistroSelado.Selar(Registro);
            // troca o último caractere do conteúdo mantendo a estrutura {mac}|{conteudo}
            var adulterado = selado.Substring(0, selado.Length - 1) +
                             (selado[^1] == 'Z' ? 'z' : 'Z');

            Assert.Equal(EstadoAbertura.Adulterado, RegistroSelado.Abrir(adulterado).Estado);
        }

        [Fact]
        public void Impressao_de_maquina_diferente_vira_adulterado()
        {
            var selado = RegistroSelado.Selar(Registro, impressaoMaquina: "MAQUINA-ORIGINAL");

            Assert.Equal(EstadoAbertura.Valido, RegistroSelado.Abrir(selado, "MAQUINA-ORIGINAL").Estado);
            Assert.Equal(EstadoAbertura.Adulterado, RegistroSelado.Abrir(selado, "OUTRA-MAQUINA").Estado);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("semseparador")]
        public void Estrutura_quebrada_vira_malformado(string? selado)
        {
            Assert.Equal(EstadoAbertura.Malformado, RegistroSelado.Abrir(selado).Estado);
        }

        [Fact]
        public void Selo_nao_base64_nao_confere()
        {
            // tem separador (estrutura ok), mas o selo não decodifica → não confere
            Assert.Equal(EstadoAbertura.Adulterado, RegistroSelado.Abrir("naoBase64###|v1|x|y").Estado);
        }

        [Fact]
        public void Nenhum_resultado_adulterado_devolve_registro()
        {
            var selado = RegistroSelado.Selar(Registro);
            var adulterado = selado + "lixo";

            var aberto = RegistroSelado.Abrir(adulterado);

            Assert.NotEqual(EstadoAbertura.Valido, aberto.Estado);
            Assert.Null(aberto.Registro);
        }
    }
}
