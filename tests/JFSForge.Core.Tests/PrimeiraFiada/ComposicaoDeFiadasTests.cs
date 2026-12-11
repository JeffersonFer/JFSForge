using JFSForge.Core.PrimeiraFiada.Completar;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using Xunit;

namespace JFSForge.Core.Tests.PrimeiraFiada
{
    /// <summary>D19: a pilha editável de fiadas — semear, reconciliar e resolver para o copiador.</summary>
    public class ComposicaoDeFiadasTests
    {
        private static readonly ConfiguracaoPrimeiraFiada Config = ConfiguracaoPrimeiraFiada.Fabrica();
        private const double Junta = 1;

        private static List<FiadaComposta> Normais(int quantas) =>
            Enumerable.Range(0, quantas).Select(_ => new FiadaComposta(TipoDeFiada.Normal, 0)).ToList();

        [Fact]
        public void Semear_Sobra12_Da14NormaisMaisBlocoDe11()
        {
            var calculo = CalculoDasFiadas.Calcular(292, Config, Junta);

            var fiadas = ComposicaoDeFiadas.Semear(calculo);

            Assert.Equal(15, fiadas.Count);
            Assert.All(fiadas.Take(14), fiada => Assert.Equal(TipoDeFiada.Normal, fiada.Tipo));
            Assert.Equal(TipoDeFiada.Bloco11, fiadas[14].Tipo);
        }

        [Fact]
        public void Reconciliar_PilhaDaAlturaDaParede_Bate()
        {
            var fiadas = Normais(14);
            fiadas.Add(new FiadaComposta(TipoDeFiada.Custom, 4)); // 14*20 + (4+1) = 285

            Assert.Equal(EstadoDaPilha.Bate, ComposicaoDeFiadas.Reconciliar(fiadas, 285, Config, Junta).Estado);
            Assert.Equal(EstadoDaPilha.Falta, ComposicaoDeFiadas.Reconciliar(fiadas, 289, Config, Junta).Estado);
            Assert.Equal(EstadoDaPilha.Passa, ComposicaoDeFiadas.Reconciliar(fiadas, 282, Config, Junta).Estado);
        }

        [Fact]
        public void Resolver_DaBasesAcumuladasParidadeEEspecialPorFiada()
        {
            var fiadas = new List<FiadaComposta>
            {
                new(TipoDeFiada.Normal, 0),
                new(TipoDeFiada.Normal, 0),
                new(TipoDeFiada.Custom, 8),
            };

            var planejadas = ComposicaoDeFiadas.Resolver(fiadas, Config, Junta);

            Assert.Equal(new[] { 1, 2, 3 }, planejadas.Select(f => f.Numero));
            Assert.Equal(new[] { 1, 2, 1 }, planejadas.Select(f => f.PadraoCopiado));
            Assert.Equal(new[] { 0.0, 20, 40 }, planejadas.Select(f => f.BaseCm));
            Assert.Null(planejadas[0].Especial);
            Assert.Null(planejadas[1].Especial);
            Assert.Equal(new FiadaEspecial(8, EhBlocoDe11: false), planejadas[2].Especial);
        }

        [Fact]
        public void Resolver_Bloco11_MarcaEspecialDeBloco11()
        {
            var fiadas = new List<FiadaComposta> { new(TipoDeFiada.Normal, 0), new(TipoDeFiada.Normal, 0), new(TipoDeFiada.Bloco11, 0) };

            var especial = ComposicaoDeFiadas.Resolver(fiadas, Config, Junta)[2].Especial;

            Assert.NotNull(especial);
            Assert.True(especial!.EhBlocoDe11);
        }

        private static Interferencia Laje(double baseCm, double topoCm, ModoDeInterferencia modo, string id = "p:1") =>
            new(id, TipoDeInterferencia.Laje, topoCm - baseCm, baseCm, topoCm, TrechoParcial: false, 500, 500, modo);

        [Fact]
        public void BasesComInterferencias_Nascer_SobeAFiadaDaLajeEAsDeCima()
        {
            var fiadas = Normais(10); // fiada normal = 20 cm; bases naturais 0,20,...,180
            var laje = Laje(140, 152, ModoDeInterferencia.Nascer); // encosta na 8ª fiada (índice 7, 140→160)

            var bases = ComposicaoDeFiadas.BasesComInterferencias(fiadas, new[] { laje }, null, Config, Junta);

            Assert.Equal(120, bases[6]);        // abaixo da laje: natural
            Assert.Equal(152, bases[7]);        // nasce no topo da laje (152), alinhada como a base da parede
            Assert.Equal(172, bases[8]);        // as de cima sobem a mesma folga (12)
            Assert.Equal(192, bases[9]);
        }

        [Fact]
        public void BasesComInterferencias_Cortar_NaoMexeNasCotas()
        {
            var fiadas = Normais(10);
            var laje = Laje(140, 152, ModoDeInterferencia.Cortar);

            var bases = ComposicaoDeFiadas.BasesComInterferencias(fiadas, new[] { laje }, null, Config, Junta);

            Assert.Equal(new[] { 0.0, 20, 40, 60, 80, 100, 120, 140, 160, 180 }, bases);
        }

        [Fact]
        public void BasesComInterferencias_ModoDaUiSobrepoeOSugerido()
        {
            var fiadas = Normais(10);
            var laje = Laje(140, 152, ModoDeInterferencia.Nascer, "p:9"); // sugerido nascer
            var modos = new Dictionary<string, ModoDeInterferencia> { ["p:9"] = ModoDeInterferencia.Cortar }; // usuário mudou

            var bases = ComposicaoDeFiadas.BasesComInterferencias(fiadas, new[] { laje }, modos, Config, Junta);

            Assert.Equal(140, bases[7]); // tratado como cortar: sem deslocamento
        }

        [Fact]
        public void Reconciliar_Nascer_CresceOTotalPelaFolga()
        {
            var fiadas = Normais(10); // total natural 200
            var laje = Laje(140, 152, ModoDeInterferencia.Nascer);

            var semLaje = ComposicaoDeFiadas.Reconciliar(fiadas, Array.Empty<Interferencia>(), null, 200, Config, Junta);
            var comLaje = ComposicaoDeFiadas.Reconciliar(fiadas, new[] { laje }, null, 200, Config, Junta);

            Assert.Equal(EstadoDaPilha.Bate, semLaje.Estado);
            Assert.Equal(212, comLaje.TotalCm);       // subiu 12 (topo da laje 152 − 140)
            Assert.Equal(EstadoDaPilha.Passa, comLaje.Estado);
        }

        [Fact]
        public void Resolver_Nascer_DaAsCotasDeslocadas()
        {
            var fiadas = Normais(10);
            var laje = Laje(140, 152, ModoDeInterferencia.Nascer);

            var planejadas = ComposicaoDeFiadas.Resolver(fiadas, new[] { laje }, null, Config, Junta);

            Assert.Equal(152, planejadas[7].BaseCm); // nasce no topo da laje (alinha como a base da parede)
            Assert.Equal(8, planejadas[7].Numero);
            // 1 fiada de preenchimento entra embaixo: a que nasce vira 9ª posição física → copia a 1ª (ímpar).
            Assert.Equal(1, planejadas[7].PadraoCopiado);
        }

        [Fact]
        public void Resolver_Nascer_ParidadeAlternaSobreOPreenchimento()
        {
            var fiadas = Normais(10);
            var laje = Laje(140, 152, ModoDeInterferencia.Nascer); // nasce na 8ª (índice 7); vazio de 13 = 1 fiada de preenchimento

            var planejadas = ComposicaoDeFiadas.Resolver(fiadas, new[] { laje }, null, Config, Junta);
            var preench = Assert.Single(Assert.Single(ComposicaoDeFiadas.PlanejarPreenchimentos(fiadas, new[] { laje }, null, Config, Junta)).Fiadas);

            // Física de baixo p/ cima: 7ª (índice 6) → preenchimento → fiada que nasce (índice 7) → de cima.
            Assert.Equal(1, planejadas[6].PadraoCopiado);  // 7ª posição física
            Assert.Equal(2, preench.Fiada.PadraoCopiado);  // preenchimento: alterna da de baixo
            Assert.Equal(1, planejadas[7].PadraoCopiado);  // a que nasce: alterna do preenchimento (não o repete)
            Assert.Equal(2, planejadas[8].PadraoCopiado);  // segue alternando
        }

        [Fact]
        public void PlanejarPreenchimentos_Cortar_NaoProduzNada()
        {
            var fiadas = Normais(10);
            var laje = Laje(140, 152, ModoDeInterferencia.Cortar);

            Assert.Empty(ComposicaoDeFiadas.PlanejarPreenchimentos(fiadas, new[] { laje }, null, Config, Junta));
        }

        [Fact]
        public void PlanejarPreenchimentos_LajeNoLimite_UmBlocoCheioForaSomeNoTrecho()
        {
            var fiadas = Normais(10);
            var laje = Laje(140, 152, ModoDeInterferencia.Nascer); // base no limite da 8ª fiada (140)

            var preench = ComposicaoDeFiadas.PlanejarPreenchimentos(fiadas, new[] { laje }, null, Config, Junta);

            var fiada = Assert.Single(Assert.Single(preench).Fiadas);
            Assert.Equal(140, fiada.Fiada.BaseCm);                 // o vazio começa no topo natural da 7ª
            Assert.Equal(8, fiada.Fiada.Numero);                   // continua a paridade
            Assert.Equal(new FiadaEspecial(11, EhBlocoDe11: true), fiada.Fiada.Especial); // vazio de 12 = bloco de 11 + junta
            Assert.Equal(12, fiada.AlturaCm);                      // fora do trecho: bloco de 11 + junta
            Assert.Equal(0, fiada.AlturaNoTrechoCm);               // no trecho: some (a laje ocupa)
        }

        [Fact]
        public void PlanejarPreenchimentos_LajeNoMeio_CortaOPreenchimentoNoTrecho()
        {
            var fiadas = Normais(10);
            var laje = Laje(145, 157, ModoDeInterferencia.Nascer); // base no meio da 8ª fiada (140→160)

            var fiada = Assert.Single(Assert.Single(ComposicaoDeFiadas.PlanejarPreenchimentos(fiadas, new[] { laje }, null, Config, Junta)).Fiadas);

            Assert.Equal(140, fiada.Fiada.BaseCm);
            Assert.Equal(5, fiada.AlturaNoTrechoCm); // no trecho corta na face inferior da laje: 145 − 140
        }
    }
}
