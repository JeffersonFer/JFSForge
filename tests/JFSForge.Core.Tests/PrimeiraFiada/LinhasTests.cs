using JFSForge.Core.PrimeiraFiada.Linhas;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    public class LinhasTests
    {
        public static IEnumerable<object[]> TodasAsLinhas()
            => RegistroDeLinhas.Todas.Select(linha => new object[] { linha.Id });

        [Fact]
        public void Registro_TemIdsUnicos()
        {
            var ids = RegistroDeLinhas.Todas.Select(linha => linha.Id).ToList();
            Assert.Equal(ids.Count, ids.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        }

        [Theory]
        [MemberData(nameof(TodasAsLinhas))]
        public void Linha_InteiroMaisJuntaEhOModulo(string id)
        {
            var linha = RegistroDeLinhas.PorId(id)!;
            var inteiro = linha.Principal(PapelPeca.Inteiro)!;

            Assert.Equal(linha.ModuloCm, inteiro.ComprimentoCm + linha.JuntaCm);
        }

        [Theory]
        [MemberData(nameof(TodasAsLinhas))]
        public void Linha_MeioMaisJuntaEhMeioModulo(string id)
        {
            var linha = RegistroDeLinhas.PorId(id)!;
            var meio = linha.Principal(PapelPeca.Meio);

            Assert.NotNull(meio);
            Assert.Equal(linha.ModuloCm / 2, meio!.ComprimentoCm + linha.JuntaCm);
        }

        [Theory]
        [MemberData(nameof(TodasAsLinhas))]
        public void Linha_PecaDeCantoAtravessaAEspessuraESobraMeioBloco(string id)
        {
            // Canto = espessura da outra parede + junta + meio bloco (amarração de meio módulo no L).
            var linha = RegistroDeLinhas.PorId(id)!;
            var canto = linha.Principal(PapelPeca.Canto)!;
            var meio = linha.Principal(PapelPeca.Meio)!;

            Assert.Equal(linha.EspessuraCm + linha.JuntaCm + meio.ComprimentoCm, canto.ComprimentoCm);
        }

        [Fact]
        public void Linha14_TemPecasEspeciaisDeCantoEDeT()
        {
            var linha = RegistroDeLinhas.PorId(Linha14x39.Id)!;

            Assert.Equal(34, linha.Principal(PapelPeca.Canto)!.ComprimentoCm);
            Assert.Equal(54, linha.Principal(PapelPeca.T)!.ComprimentoCm);
            Assert.Equal(new[] { 9, 4 }, linha.ComPapel(PapelPeca.Compensador).Select(peca => peca.ComprimentoCm));
        }

        [Fact]
        public void Linha14_PecaDeTCobreAEspessuraComMeioBlocoDeCadaLado()
        {
            var linha = RegistroDeLinhas.PorId(Linha14x39.Id)!;
            var meio = linha.Principal(PapelPeca.Meio)!.ComprimentoCm;

            Assert.Equal(meio + linha.JuntaCm + linha.EspessuraCm + linha.JuntaCm + meio,
                         linha.Principal(PapelPeca.T)!.ComprimentoCm);
        }

        [Fact]
        public void Linha19_UsaOInteiroComoCantoENaoTemPecaDeT()
        {
            var linha = RegistroDeLinhas.PorId(Linha19x39.Id)!;
            var inteiro = linha.Principal(PapelPeca.Inteiro)!;

            Assert.Same(inteiro, linha.Principal(PapelPeca.Canto));
            Assert.False(linha.Tem(PapelPeca.T));
        }

        [Theory]
        [InlineData(14.0, "14x39")]
        [InlineData(14.3, "14x39")]
        [InlineData(19.0, "19x39")]
        [InlineData(18.6, "19x39")]
        public void PorEspessura_EncontraALinhaDentroDaTolerancia(double espessura, string esperado)
        {
            Assert.Equal(esperado, RegistroDeLinhas.PorEspessura(espessura, 0.5)?.Id);
        }

        [Theory]
        [InlineData(11.5)]
        [InlineData(15.0)]
        [InlineData(24.0)]
        public void PorEspessura_RetornaNuloQuandoNenhumaLinhaServe(double espessura)
        {
            Assert.Null(RegistroDeLinhas.PorEspessura(espessura, 0.5));
        }

        [Fact]
        public void Linha_RejeitaComprimentosRepetidos()
        {
            Assert.Throws<ArgumentException>(() => new LinhaDeBlocos("X", "X", 14, 40, 1, new[]
            {
                new PecaDaLinha(39, "A", PapelPeca.Inteiro),
                new PecaDaLinha(39, "B", PapelPeca.Canto),
            }));
        }

        [Fact]
        public void Linha_ExigePecaInteira()
        {
            Assert.Throws<ArgumentException>(() => new LinhaDeBlocos("X", "X", 14, 40, 1, new[]
            {
                new PecaDaLinha(19, "A", PapelPeca.Meio),
            }));
        }
    }
}
