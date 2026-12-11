using JFSForge.Core.Agrupador;
using Xunit;

namespace JFSForge.Core.Tests.Agrupador
{
    /// <summary>docs/agrupador.md G6/G7 (estados e mestra), G10 (cadeia) e G12 (divergência bloqueia, sem subfamília).</summary>
    public class FamiliaECadeiaTests
    {
        private static AssinaturaDaParede Assinatura(double comprimento = 300, bool amarraNoFim = false) =>
            new(comprimento, 280, Array.Empty<AberturaNaAssinatura>(),
                new[] { new NoDaParede(0, true), new NoDaParede(comprimento, amarraNoFim) },
                Array.Empty<InterferenciaNaAssinatura>());

        // ── Avaliação (G6/G7/G12) ──

        [Fact]
        public void GrupoSemRepeticoes_ParedeUnica()
        {
            var familia = AvaliadorDeFamilia.Avaliar("F", new[] { new ParedeDaFamilia("P1", Assinatura()) }, null);

            Assert.True(familia.SemRepeticoes);
            Assert.Equal(EstadoDaParede.Unica, familia.Paredes[0].Estado);
        }

        [Fact]
        public void Mestra_GravadaVence_SenaoAPrimeiraTrabalhada()
        {
            var paredes = new[]
            {
                new ParedeDaFamilia("P1", Assinatura()),
                new ParedeDaFamilia("P2", Assinatura(), OrdemDeTrabalho: 20),
                new ParedeDaFamilia("P3", Assinatura(), OrdemDeTrabalho: 10),
            };

            Assert.Equal("P3", AvaliadorDeFamilia.Avaliar("F", paredes, null).MestraId);
            Assert.Equal("P2", AvaliadorDeFamilia.Avaliar("F", paredes, "P2").MestraId);
            Assert.Equal("P3", AvaliadorDeFamilia.Avaliar("F", paredes, "APAGADA").MestraId);
        }

        [Fact]
        public void MembroDivergente_BloqueiaAFamiliaSemSubfamilia()
        {
            var familia = AvaliadorDeFamilia.Avaliar("F", new[]
            {
                new ParedeDaFamilia("P1", Assinatura()),
                new ParedeDaFamilia("P2", Assinatura()),
                new ParedeDaFamilia("P3", Assinatura(amarraNoFim: true)),
            }, "P1");

            Assert.True(familia.Bloqueada);
            Assert.Equal(new[] { "P3" }, familia.Divergentes.Select(d => d.Id));
            Assert.Equal(EstadoDaParede.Membro, familia.Parede("P2")!.Estado);
            Assert.NotNull(AvaliadorDeFamilia.PodeSerMestra(familia, "P2"));
        }

        [Fact]
        public void ComReferencia_QualquerInstanciaViraOrigem()
        {
            // Tipo do grupo: P1 normal, P2 espelhada, P3 invertida e espelhada.
            var familia = AvaliadorDeFamilia.Avaliar("F", new[]
            {
                new ParedeDaFamilia("P1", Assinatura()),
                new ParedeDaFamilia("P2", Assinatura(), Espelhada: true),
                new ParedeDaFamilia("P3", ComparadorDeAssinaturas.Inverter(Assinatura()), Espelhada: true, Sentido: Sentido.Invertido),
            }, "P1");

            var porP2 = familia.ComReferencia("P2");

            Assert.Equal("P2", porP2.MestraId);
            Assert.Equal(EstadoDaParede.Membro, porP2.Parede("P1")!.Estado);
            Assert.True(porP2.Parede("P1")!.Espelhada);               // P1 é o espelho de P2
            Assert.Equal(Sentido.Mesmo, porP2.Parede("P1")!.Sentido);
            Assert.False(porP2.Parede("P3")!.Espelhada);              // as duas espelhadas: entre si, não
            Assert.Equal(Sentido.Invertido, porP2.Parede("P3")!.Sentido);
            Assert.Same(familia, familia.ComReferencia("P1"));
        }

        [Fact]
        public void SentidoEEspelho_RelativosAMestra()
        {
            // P2 foi espelhada e lida ao contrário em relação ao tipo do grupo; a mestra P1 também foi espelhada.
            var invertida = ComparadorDeAssinaturas.Inverter(Assinatura(amarraNoFim: true)) with { };
            var familia = AvaliadorDeFamilia.Avaliar("F", new[]
            {
                new ParedeDaFamilia("P1", Assinatura(amarraNoFim: true), Espelhada: true),
                new ParedeDaFamilia("P2", invertida, Espelhada: true, Sentido: Sentido.Invertido),
            }, "P1");

            var p2 = familia.Parede("P2")!;
            Assert.Equal(EstadoDaParede.Membro, p2.Estado);
            Assert.Equal(Sentido.Invertido, p2.Sentido);
            Assert.False(p2.Espelhada); // as duas espelhadas em relação ao tipo = iguais entre si
        }

        // ── Cadeia (G10) ──
        //
        //   Família A (300 cm): A1 mestra, A2 membro, A3 membro invertido.
        //   Família B (200 cm): B1 mestra, B2 membro.
        //   A1 —(300 | 0)— B1      A2 —(300 | 0)— B2      A3 —(0 | 150)— U9 (parede única)
        //   (A3 é invertido: o nó a 300 da mestra cai no 0 dele.)

        private static FamiliaAvaliada Familia(string id, double comprimento, params (string Id, Sentido Sentido)[] paredes) =>
            AvaliadorDeFamilia.Avaliar(id,
                paredes.Select(p => new ParedeDaFamilia(p.Id,
                    p.Sentido == Sentido.Invertido ? ComparadorDeAssinaturas.Inverter(Assinatura(comprimento)) : Assinatura(comprimento),
                    Sentido: p.Sentido)).ToList(),
                paredes[0].Id);

        private static Dictionary<string, IReadOnlyList<NoDaParede>> Nos(params (string Parede, double Pos, string Vizinha, double PosNaVizinha)[] nos)
        {
            var mapa = new Dictionary<string, List<NoDaParede>>();
            void Acrescentar(string parede, double pos, string vizinha, double posNaVizinha)
            {
                if (!mapa.TryGetValue(parede, out var lista))
                    mapa[parede] = lista = new List<NoDaParede>();
                lista.Add(new NoDaParede(pos, true, vizinha, posNaVizinha));
            }
            foreach (var (parede, pos, vizinha, posNaVizinha) in nos)
            {
                Acrescentar(parede, pos, vizinha, posNaVizinha);
                Acrescentar(vizinha, posNaVizinha, parede, pos);
            }
            return mapa.ToDictionary(p => p.Key, p => (IReadOnlyList<NoDaParede>)p.Value);
        }

        private static readonly FamiliaAvaliada FamiliaA = Familia("A", 300, ("A1", Sentido.Mesmo), ("A2", Sentido.Mesmo), ("A3", Sentido.Invertido));
        private static readonly FamiliaAvaliada FamiliaB = Familia("B", 200, ("B1", Sentido.Mesmo), ("B2", Sentido.Mesmo));

        private static readonly Dictionary<string, IReadOnlyList<NoDaParede>> Planta = Nos(
            ("A1", 300, "B1", 0),
            ("A2", 300, "B2", 0),
            ("A3", 0, "U9", 150));

        [Fact]
        public void MudancaNoMeio_SoReplica()
        {
            var plano = CadeiaDePropagacao.Planejar(new[] { FamiliaA, FamiliaB }, Planta, new[] { new AlteracaoDeParede("A1") });

            Assert.False(plano.Bloqueado);
            Assert.Empty(plano.Reprocessar);
            Assert.Equal(new[] { "A" }, plano.FamiliasParaReplicar);
        }

        [Fact]
        public void No_VizinhaImagemAcompanha_ParedeUnicaEReprocessada()
        {
            // A ferramenta mexeu na A1 e na B1 no nó entre elas.
            var plano = CadeiaDePropagacao.Planejar(new[] { FamiliaA, FamiliaB }, Planta, new[]
            {
                new AlteracaoDeParede("A1", 300),
                new AlteracaoDeParede("B1", 0),
            });

            Assert.False(plano.Bloqueado);
            Assert.Equal(new[] { "A", "B" }, plano.FamiliasParaReplicar);
            // B2 é a imagem da B1 no A2: acompanha pela família B. A U9 (única) encosta no A3: é refeita no nó dela.
            var reprocesso = Assert.Single(plano.Reprocessar);
            Assert.Equal("U9", reprocesso.ParedeId);
            Assert.Equal(new[] { 150.0 }, reprocesso.NosCm);
            Assert.Contains("U9", plano.Alcance);
        }

        [Fact]
        public void VizinhaDeOutraFamilia_RefeitaNaMestraDelaESemLaco()
        {
            // No lugar da U9, a A3 encosta em C2 (membro invertido da família C, 200 cm) a 50 cm dela → 150 cm na mestra C1.
            // A C1, nesse nó, encosta numa única U7; a C2 encosta na A3 — que volta para o nó já visitado da A1 (sem laço).
            var familiaC = Familia("C", 200, ("C1", Sentido.Mesmo), ("C2", Sentido.Invertido));
            var planta = Nos(
                ("A1", 300, "B1", 0),
                ("A2", 300, "B2", 0),
                ("A3", 0, "C2", 50),
                ("C1", 150, "U7", 0));

            var plano = CadeiaDePropagacao.Planejar(new[] { FamiliaA, FamiliaB, familiaC }, planta, new[]
            {
                new AlteracaoDeParede("A1", 300),
                new AlteracaoDeParede("B1", 0),
            });

            Assert.False(plano.Bloqueado);
            var reprocesso = Assert.Single(plano.Reprocessar);
            Assert.Equal("C1", reprocesso.ParedeId);
            Assert.Equal(new[] { 150.0 }, reprocesso.NosCm);
            Assert.Equal(new[] { "A", "B", "C" }, plano.FamiliasParaReplicar);
        }

        [Fact]
        public void FamiliaDivergenteNoCaminho_BloqueiaTudo()
        {
            var bDivergente = AvaliadorDeFamilia.Avaliar("B", new[]
            {
                new ParedeDaFamilia("B1", Assinatura(200)),
                new ParedeDaFamilia("B2", Assinatura(200, amarraNoFim: true)),
            }, "B1");

            var plano = CadeiaDePropagacao.Planejar(new[] { FamiliaA, bDivergente }, Planta, new[]
            {
                new AlteracaoDeParede("A1", 300),
                new AlteracaoDeParede("B1", 0),
            });

            Assert.True(plano.Bloqueado);
            Assert.Empty(plano.Reprocessar);
            Assert.Empty(plano.FamiliasParaReplicar);
            Assert.Contains(plano.Bloqueios, b => b.Contains("B2"));
        }

        [Fact]
        public void VizinhaMembroMexidaPelaFerramenta_RefeitaNaMestraDela()
        {
            // A ferramenta mexeu na A1 e, no nó, na B2 (membro): a mudança tem de nascer na mestra B1.
            var planta = Nos(("A1", 300, "B2", 0), ("A2", 300, "B1", 0));

            var plano = CadeiaDePropagacao.Planejar(new[] { FamiliaA, FamiliaB }, planta, new[]
            {
                new AlteracaoDeParede("A1", 300),
                new AlteracaoDeParede("B2", 0),
            });

            Assert.False(plano.Bloqueado);
            Assert.Contains(plano.Reprocessar, r => r.ParedeId == "B1");
            Assert.DoesNotContain(plano.Reprocessar, r => r.ParedeId == "B2");
        }

        [Fact]
        public void NoEmT_CadaVizinhaDoMembroConta()
        {
            // No nó a 300 a A1 tem duas vizinhas (T): B1 e U5. O A2 tem B2 (imagem da B1) e U6 (única): só a U6 é refeita.
            var planta = Nos(
                ("A1", 300, "B1", 0), ("A1", 300, "U5", 100),
                ("A2", 300, "B2", 0), ("A2", 300, "U6", 100));
            var juntos = planta.ToDictionary(p => p.Key, p => (IReadOnlyList<NoDaParede>)p.Value
                .GroupBy(n => n.PosicaoCm)
                .Select(g => new NoDaParede(g.Key, true, g.SelectMany(n => n.ListaDeVizinhas).ToList()))
                .ToList());

            var plano = CadeiaDePropagacao.Planejar(new[] { FamiliaA, FamiliaB }, juntos, new[]
            {
                new AlteracaoDeParede("A1", 300), new AlteracaoDeParede("B1", 0), new AlteracaoDeParede("U5", 100),
            });

            var reprocesso = Assert.Single(plano.Reprocessar);
            Assert.Equal("U6", reprocesso.ParedeId);
        }

        [Fact]
        public void QualquerInstanciaComoReferencia_CadeiaParteDela()
        {
            // Sem mestra (09/12): a A3 (invertida) foi a editada; o editor rebaseia a família nela antes de planejar.
            var aPelaA3 = FamiliaA.ComReferencia("A3");
            var plano = CadeiaDePropagacao.Planejar(new[] { aPelaA3, FamiliaB }, Planta, new[] { new AlteracaoDeParede("A3", 0) });

            Assert.False(plano.Bloqueado);
            // O nó 0 da A3 é o 300 da A1 e da A2: as vizinhas B1/B2 não são imagem da U9, então a B é refeita na B1 e replicada.
            var reprocesso = Assert.Single(plano.Reprocessar);
            Assert.Equal("B1", reprocesso.ParedeId);
            Assert.Equal(new[] { 0.0 }, reprocesso.NosCm);
            Assert.Equal(new[] { "A", "B" }, plano.FamiliasParaReplicar);
        }

        [Fact]
        public void DuasInstanciasNaRodada_UltimaVenceSemBloquear()
        {
            // A1 é a mestra (a última editada); A2 também foi mexida (ex.: completar em todas): é sobrescrita, com aviso.
            var plano = CadeiaDePropagacao.Planejar(new[] { FamiliaA }, Planta,
                new[] { new AlteracaoDeParede("A2"), new AlteracaoDeParede("A1") });

            Assert.False(plano.Bloqueado);
            Assert.Equal(new[] { "A" }, plano.FamiliasParaReplicar);
            Assert.Contains(plano.Avisos, a => a.Contains("A2") && a.Contains("sobrescrita") && a.Contains("A1"));
        }
    }
}
