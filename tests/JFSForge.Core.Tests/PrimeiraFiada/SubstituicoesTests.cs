using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Existentes;
using JFSForge.Core.PrimeiraFiada.Geometria;
using JFSForge.Core.PrimeiraFiada.Nos;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>Fase 5: detecção dos pares vizinhos que valem uma troca (34+19 → 54, 39+19 → 54+4).</summary>
    public class SubstituicoesTests
    {
        private static readonly Vetor2 Direcao = new(1, 0);

        private static BlocoExistente Bloco(string id, double centroX, int comprimento)
            => new(new Vetor2(centroX, 0), Direcao, comprimento, 14, id);

        private static Dictionary<string, EixoDeParede> UmaParede()
            => new() { ["1"] = new EixoDeParede("1", new Vetor2(0, 0), new Vetor2(400, 0), 14, 1) };

        /// <summary>Centro do próximo bloco encostado (junta de 1 cm) ao anterior.</summary>
        private static double DepoisDe(double centroAnterior, int comprimentoAnterior, int comprimento)
            => centroAnterior + comprimentoAnterior / 2.0 + 1 + comprimento / 2.0;

        [Fact]
        public void Detecta_34_mais_19_como_um_caso()
        {
            var a = Bloco("1", 17, 34);                       // 34 em 0..34
            var b = Bloco("2", DepoisDe(17, 34, 19), 19);     // 19 encostado

            var casos = DetectorDeSubstituicoes.Detectar(new[] { a, b }, UmaParede(), new Tolerancias());

            var caso = Assert.Single(casos);
            Assert.Equal(TipoDeSubstituicao.TrintaQuatroMaisDezenove, caso.Tipo);
            Assert.Equal("1", caso.Maior.Identificador);
            Assert.Equal("2", caso.Dezenove.Identificador);
        }

        [Fact]
        public void Detecta_39_mais_19_e_marca_o_39_como_maior_mesmo_fora_de_ordem()
        {
            var dezenove = Bloco("2", 9.5, 19);                       // 19 em 0..19
            var trintaNove = Bloco("1", DepoisDe(9.5, 19, 39), 39);   // 39 encostado, depois do 19

            var casos = DetectorDeSubstituicoes.Detectar(new[] { trintaNove, dezenove }, UmaParede(), new Tolerancias());

            var caso = Assert.Single(casos);
            Assert.Equal(TipoDeSubstituicao.TrintaNoveMaisDezenove, caso.Tipo);
            Assert.Equal("1", caso.Maior.Identificador);          // o 39
            Assert.Equal("2", caso.Dezenove.Identificador);       // o 19
        }

        [Fact]
        public void Nao_detecta_par_que_nao_e_alvo()
        {
            var a = Bloco("1", 19.5, 39);
            var b = Bloco("2", DepoisDe(19.5, 39, 39), 39);   // 39+39, não é alvo

            var casos = DetectorDeSubstituicoes.Detectar(new[] { a, b }, UmaParede(), new Tolerancias());

            Assert.Empty(casos);
        }

        [Fact]
        public void Nao_detecta_quando_os_blocos_estao_separados()
        {
            var a = Bloco("1", 17, 34);
            var b = Bloco("2", 200, 19);   // longe, não encostados

            var casos = DetectorDeSubstituicoes.Detectar(new[] { a, b }, UmaParede(), new Tolerancias());

            Assert.Empty(casos);
        }
    }
}
