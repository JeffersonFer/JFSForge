using System;
using JFSForge.Core.Seguranca;

namespace JFSForge.Core.Tests.Seguranca
{
    public class LicencaTests
    {
        private const string Impressao = "impressao-desta-maquina-abc123";
        private static readonly DateTime Agora = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

        private static (byte[] pub, byte[] priv) Par() => AssinadorDeLicenca.GerarParDeChaves();

        private static Licenca LicencaPadrao(string impressao = Impressao, int diasDeValidade = 365) =>
            new(impressao, Agora.AddDays(diasDeValidade), Agora, cliente: "Cliente Teste | Ltda");

        [Fact]
        public void Licenca_valida_e_aceita()
        {
            var (pub, priv) = Par();
            var lic = AssinadorDeLicenca.Assinar(LicencaPadrao(), priv);

            var r = VerificadorDeLicenca.Verificar(lic, pub, Impressao, Agora);

            Assert.Equal(EstadoLicenca.Valida, r.Estado);
            Assert.Equal("Cliente Teste | Ltda", r.Licenca!.Cliente); // cliente com '|' sobrevive
        }

        [Fact]
        public void Impressao_de_outra_maquina_nao_autoriza()
        {
            var (pub, priv) = Par();
            var lic = AssinadorDeLicenca.Assinar(LicencaPadrao(impressao: "maquina-do-cliente-X"), priv);

            var r = VerificadorDeLicenca.Verificar(lic, pub, "minha-maquina-Y", Agora);

            Assert.Equal(EstadoLicenca.OutraMaquina, r.Estado);
        }

        [Fact]
        public void Licenca_vencida_vira_expirada()
        {
            var (pub, priv) = Par();
            var lic = AssinadorDeLicenca.Assinar(LicencaPadrao(diasDeValidade: 10), priv);

            var r = VerificadorDeLicenca.Verificar(lic, pub, Impressao, Agora.AddDays(20));

            Assert.Equal(EstadoLicenca.Expirada, r.Estado);
        }

        [Fact]
        public void Conteudo_adulterado_e_invalido()
        {
            var (pub, priv) = Par();
            var lic = AssinadorDeLicenca.Assinar(LicencaPadrao(), priv);
            var adulterado = lic.Substring(0, lic.Length - 1) + (lic[^1] == 'a' ? 'b' : 'a');

            var r = VerificadorDeLicenca.Verificar(adulterado, pub, Impressao, Agora);

            Assert.Equal(EstadoLicenca.Invalida, r.Estado);
        }

        [Fact]
        public void Assinada_por_outra_chave_e_invalida()
        {
            var (_, priv) = Par();
            var (outraPub, _) = Par();
            var lic = AssinadorDeLicenca.Assinar(LicencaPadrao(), priv);

            var r = VerificadorDeLicenca.Verificar(lic, outraPub, Impressao, Agora);

            Assert.Equal(EstadoLicenca.Invalida, r.Estado);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Sem_conteudo_e_ausente(string? conteudo)
        {
            var (pub, _) = Par();
            Assert.Equal(EstadoLicenca.Ausente, VerificadorDeLicenca.Verificar(conteudo, pub, Impressao, Agora).Estado);
        }

        [Fact]
        public void Sem_chave_publica_configurada_e_ausente()
        {
            var (_, priv) = Par();
            var lic = AssinadorDeLicenca.Assinar(LicencaPadrao(), priv);

            Assert.Equal(EstadoLicenca.Ausente,
                VerificadorDeLicenca.Verificar(lic, Array.Empty<byte>(), Impressao, Agora).Estado);
        }

        [Fact]
        public void Estrutura_sem_separador_e_invalida()
        {
            var (pub, _) = Par();
            Assert.Equal(EstadoLicenca.Invalida,
                VerificadorDeLicenca.Verificar("semseparadoraqui", pub, Impressao, Agora).Estado);
        }

        [Fact]
        public void Canonico_round_trip()
        {
            var original = LicencaPadrao();

            var lido = Licenca.TentarDoCanonico(original.ParaCanonico());

            Assert.NotNull(lido);
            Assert.Equal(original.ImpressaoMaquina, lido!.ImpressaoMaquina);
            Assert.Equal(original.ValidadeUtc, lido.ValidadeUtc);
            Assert.Equal(original.EmitidaEmUtc, lido.EmitidaEmUtc);
            Assert.Equal(original.Cliente, lido.Cliente);
        }
    }
}
