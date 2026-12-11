using JFSForge.Core.Agrupador;
using JFSForge.Core.PrimeiraFiada.Geometria;
using Xunit;

namespace JFSForge.Core.Tests.Agrupador
{
    /// <summary>docs/agrupador.md G4/G5: igualdade exata (0,1 cm), nó = só se amarra, interferência diverge; espelho/sentido.</summary>
    public class AssinaturaETransformacaoTests
    {
        private static AssinaturaDaParede Parede(
            double comprimento = 300, double altura = 280,
            AberturaNaAssinatura[]? aberturas = null, NoDaParede[]? nos = null, InterferenciaNaAssinatura[]? interferencias = null) =>
            new(comprimento, altura,
                aberturas ?? new[] { new AberturaNaAssinatura(60, 120, 100, 220) },
                nos ?? new[] { new NoDaParede(0, Amarra: true), new NoDaParede(300, Amarra: false) },
                interferencias ?? Array.Empty<InterferenciaNaAssinatura>());

        [Fact]
        public void Iguais_DentroDe0v1Cm()
        {
            var membro = Parede(comprimento: 300.1, aberturas: new[] { new AberturaNaAssinatura(60.05, 120, 100, 220) });

            Assert.True(ComparadorDeAssinaturas.Comparar(Parede(), membro, Sentido.Mesmo).Iguais);
        }

        [Fact]
        public void Diverge_Com0v2CmEExplicaOPorque()
        {
            var membro = Parede(comprimento: 300.2);

            var comparacao = ComparadorDeAssinaturas.Comparar(Parede(), membro, Sentido.Mesmo);

            Assert.False(comparacao.Iguais);
            Assert.Contains(comparacao.Divergencias, d => d.StartsWith("Comprimento"));
        }

        [Fact]
        public void No_SoImportaSeAmarra()
        {
            var membro = Parede(nos: new[] { new NoDaParede(0, true, "OUTRA", 77), new NoDaParede(300, Amarra: true) });

            var comparacao = ComparadorDeAssinaturas.Comparar(Parede(), membro, Sentido.Mesmo);

            Assert.False(comparacao.Iguais);
            var divergencia = Assert.Single(comparacao.Divergencias);
            Assert.Contains("Nó a 300 cm", divergencia);
        }

        [Fact]
        public void No_AmarraDesconhecida_NaoDiverge()
        {
            // Membro ainda sem blocos no nó (nem ele nem a vizinha): não se sabe se amarra — não é divergência.
            var membro = Parede(nos: new[] { new NoDaParede(0, Amarra: null), new NoDaParede(300, Amarra: null) });

            Assert.True(ComparadorDeAssinaturas.Comparar(Parede(), membro, Sentido.Mesmo).Iguais);
        }

        [Fact]
        public void Interferencia_SoNoMembro_Diverge()
        {
            var membro = Parede(interferencias: new[] { new InterferenciaNaAssinatura(0, 300, 150, 162) });

            Assert.False(ComparadorDeAssinaturas.Comparar(Parede(), membro, Sentido.Mesmo).Iguais);
        }

        [Fact]
        public void SentidoInvertido_LeOMembroDoFimParaOInicio()
        {
            // A mesma parede lida ao contrário: abertura de 180 a 240, nós trocados de ponta.
            var invertida = Parede(
                aberturas: new[] { new AberturaNaAssinatura(180, 240, 100, 220) },
                nos: new[] { new NoDaParede(0, Amarra: false), new NoDaParede(300, Amarra: true) });

            Assert.False(ComparadorDeAssinaturas.Comparar(Parede(), invertida, Sentido.Mesmo).Iguais);
            Assert.True(ComparadorDeAssinaturas.Comparar(Parede(), invertida, Sentido.Invertido).Iguais);
            Assert.Equal(Sentido.Invertido, ComparadorDeAssinaturas.CompararEmQualquerSentido(Parede(), invertida).Sentido);
        }

        // Mestra no eixo X a partir da origem; membro girado 90°, começando em (1000, 0), um pavimento acima.
        private static readonly ReferencialDaParede Mestra = new(new Vetor2(0, 0), new Vetor2(1, 0), 0);
        private static readonly ReferencialDaParede Membro = new(new Vetor2(1000, 0), new Vetor2(0, 1), 300);

        [Theory]
        [InlineData(Sentido.Mesmo, false, 980, 100)]   // giro de 90°: v à esquerda continua à esquerda
        [InlineData(Sentido.Invertido, false, 1020, 200)] // u ↦ 300 − u e v troca de lado (giro de 180° na parede)
        [InlineData(Sentido.Mesmo, true, 1020, 100)]   // espelhada: v troca de lado
        [InlineData(Sentido.Invertido, true, 980, 200)]  // espelhada e invertida: u troca, v volta
        public void Ponto_LevadoParaOMembro(Sentido sentido, bool espelhada, double x, double y)
        {
            var transformacao = new TransformacaoDeMembro(Mestra, Membro, 300, sentido, espelhada);

            var (ponto, z) = transformacao.Ponto(new Vetor2(100, 20), 50);

            Assert.Equal(x, ponto.X, 6);
            Assert.Equal(y, ponto.Y, 6);
            Assert.Equal(350, z, 6);
        }

        [Fact]
        public void Direcao_AcompanhaOSentido()
        {
            var mesmo = new TransformacaoDeMembro(Mestra, Membro, 300, Sentido.Mesmo, false);
            var invertido = new TransformacaoDeMembro(Mestra, Membro, 300, Sentido.Invertido, false);

            Assert.Equal(new Vetor2(0, 1), Arredondar(mesmo.Direcao(new Vetor2(1, 0))));
            Assert.Equal(new Vetor2(0, -1), Arredondar(invertido.Direcao(new Vetor2(1, 0))));
        }

        private static Vetor2 Arredondar(Vetor2 v) => new(Math.Round(v.X, 9) + 0.0, Math.Round(v.Y, 9) + 0.0);
    }
}
