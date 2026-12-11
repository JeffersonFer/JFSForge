using System.Globalization;

namespace JFSForge.Core.Agrupador
{
    /// <summary>
    /// Como a posição ao longo de um membro corresponde à da mestra: <see cref="Mesmo"/> = o início de um é o início do
    /// outro; <see cref="Invertido"/> = o início de um é o fim do outro (u ↦ comprimento − u).
    /// </summary>
    public enum Sentido { Mesmo, Invertido }

    /// <summary>Abertura no referencial da parede (cm): trecho ao longo dela e faixa de altura a partir da base.</summary>
    public sealed record AberturaNaAssinatura(double InicioCm, double FimCm, double PeitorilCm, double TopoCm);

    /// <summary>Laje/patamar que corta a parede (cm, mesmo referencial). G4: interferência diferente = diverge.</summary>
    public sealed record InterferenciaNaAssinatura(double InicioCm, double FimCm, double BaseCm, double TopoCm);

    /// <summary>Uma vizinha num nó e a posição do mesmo nó ao longo dela (cm).</summary>
    public sealed record VizinhaNoNo(string ParedeId, double PosicaoCm);

    /// <summary>
    /// Nó da parede: posição ao longo dela e as vizinhas (uma no L, duas no T, três na cruz). Na assinatura só entra
    /// <see cref="Amarra"/> (G4: a 1ª fiada da parede amarra no nó ou não) — nada da vizinha. Null = ainda não se sabe
    /// (ninguém tem bloco no nó): não diverge de nada.
    /// </summary>
    public sealed record NoDaParede(double PosicaoCm, bool? Amarra, IReadOnlyList<VizinhaNoNo>? Vizinhas = null)
    {
        public NoDaParede(double posicaoCm, bool? amarra, string vizinhaId, double posicaoNaVizinhaCm)
            : this(posicaoCm, amarra, new[] { new VizinhaNoNo(vizinhaId, posicaoNaVizinhaCm) }) { }

        public IReadOnlyList<VizinhaNoNo> ListaDeVizinhas => Vizinhas ?? Array.Empty<VizinhaNoNo>();
    }

    /// <summary>
    /// G4: o que define "paredes iguais", no referencial da própria parede (u ao longo, a partir do início; alturas a
    /// partir da base). O tipo de parede do Revit não entra.
    /// </summary>
    public sealed record AssinaturaDaParede(
        double ComprimentoCm,
        double AlturaCm,
        IReadOnlyList<AberturaNaAssinatura> Aberturas,
        IReadOnlyList<NoDaParede> Nos,
        IReadOnlyList<InterferenciaNaAssinatura> Interferencias);

    /// <summary>Resultado de comparar um membro com a mestra; <see cref="Divergencias"/> explica ao usuário o que não bate.</summary>
    public sealed record ComparacaoDeAssinaturas(bool Iguais, Sentido Sentido, IReadOnlyList<string> Divergencias);

    /// <summary>
    /// Compara assinaturas (G4/G5). Tolerância exata (0,1 cm). Não existe "parecida": ou é igual, ou diverge e o usuário
    /// resolve (G12) — o comparador só explica o porquê.
    /// </summary>
    public static class ComparadorDeAssinaturas
    {
        public const double ToleranciaCm = 0.1;
        private const double Folga = 1e-6;

        /// <summary>Compara com o membro lido no <paramref name="sentido"/> dado (no grupo nativo ele sai da transformação).</summary>
        public static ComparacaoDeAssinaturas Comparar(AssinaturaDaParede mestra, AssinaturaDaParede membro, Sentido sentido)
        {
            var divergencias = new List<string>();
            var lido = sentido == Sentido.Invertido ? Inverter(membro) : membro;

            if (!Igual(mestra.ComprimentoCm, membro.ComprimentoCm))
                divergencias.Add($"Comprimento: {Cm(membro.ComprimentoCm)} (no grupo {Cm(mestra.ComprimentoCm)}).");
            if (!Igual(mestra.AlturaCm, membro.AlturaCm))
                divergencias.Add($"Altura: {Cm(membro.AlturaCm)} (no grupo {Cm(mestra.AlturaCm)}).");

            CompararAberturas(mestra.Aberturas, lido.Aberturas, divergencias);
            CompararNos(mestra.Nos, lido.Nos, divergencias);
            CompararInterferencias(mestra.Interferencias, lido.Interferencias, divergencias);

            return new ComparacaoDeAssinaturas(divergencias.Count == 0, sentido, divergencias);
        }

        /// <summary>Plano B (sem transformação conhecida): tenta os dois sentidos; diverge só se nenhum bate.</summary>
        public static ComparacaoDeAssinaturas CompararEmQualquerSentido(AssinaturaDaParede mestra, AssinaturaDaParede membro)
        {
            var mesmo = Comparar(mestra, membro, Sentido.Mesmo);
            if (mesmo.Iguais)
                return mesmo;
            var invertido = Comparar(mestra, membro, Sentido.Invertido);
            return invertido.Iguais || invertido.Divergencias.Count < mesmo.Divergencias.Count ? invertido : mesmo;
        }

        /// <summary>A mesma parede lida do fim para o início.</summary>
        public static AssinaturaDaParede Inverter(AssinaturaDaParede a)
        {
            var l = a.ComprimentoCm;
            return a with
            {
                Aberturas = a.Aberturas.Select(x => x with { InicioCm = l - x.FimCm, FimCm = l - x.InicioCm }).ToList(),
                Nos = a.Nos.Select(n => n with { PosicaoCm = l - n.PosicaoCm }).ToList(),
                Interferencias = a.Interferencias.Select(x => x with { InicioCm = l - x.FimCm, FimCm = l - x.InicioCm }).ToList(),
            };
        }

        private static void CompararAberturas(IReadOnlyList<AberturaNaAssinatura> mestra, IReadOnlyList<AberturaNaAssinatura> membro, List<string> divergencias)
        {
            var a = mestra.OrderBy(x => x.InicioCm).ToList();
            var b = membro.OrderBy(x => x.InicioCm).ToList();
            if (a.Count != b.Count)
            {
                divergencias.Add($"Aberturas: {b.Count} (no grupo {a.Count}).");
                return;
            }
            for (var i = 0; i < a.Count; i++)
            {
                if (!Igual(a[i].InicioCm, b[i].InicioCm) || !Igual(a[i].FimCm, b[i].FimCm))
                    divergencias.Add($"Abertura {i + 1}: de {Cm(b[i].InicioCm)} a {Cm(b[i].FimCm)} (no grupo de {Cm(a[i].InicioCm)} a {Cm(a[i].FimCm)}).");
                else if (!Igual(a[i].PeitorilCm, b[i].PeitorilCm) || !Igual(a[i].TopoCm, b[i].TopoCm))
                    divergencias.Add($"Abertura {i + 1}: altura de {Cm(b[i].PeitorilCm)} a {Cm(b[i].TopoCm)} (no grupo de {Cm(a[i].PeitorilCm)} a {Cm(a[i].TopoCm)}).");
            }
        }

        private static void CompararNos(IReadOnlyList<NoDaParede> mestra, IReadOnlyList<NoDaParede> membro, List<string> divergencias)
        {
            foreach (var no in mestra)
            {
                var par = membro.FirstOrDefault(n => Igual(n.PosicaoCm, no.PosicaoCm));
                if (par is null)
                    divergencias.Add($"Nó a {Cm(no.PosicaoCm)}: só nas outras paredes do grupo.");
                else if (par.Amarra is { } amarraNoMembro && no.Amarra is { } amarraNaMestra && amarraNoMembro != amarraNaMestra)
                    divergencias.Add($"Nó a {Cm(no.PosicaoCm)}: a 1ª fiada {(amarraNoMembro ? "amarra" : "não amarra")} (no grupo {(amarraNaMestra ? "amarra" : "não amarra")}).");
            }
            foreach (var no in membro.Where(n => !mestra.Any(m => Igual(m.PosicaoCm, n.PosicaoCm))))
                divergencias.Add($"Nó a {Cm(no.PosicaoCm)}: não existe nas outras paredes do grupo.");
        }

        private static void CompararInterferencias(IReadOnlyList<InterferenciaNaAssinatura> mestra, IReadOnlyList<InterferenciaNaAssinatura> membro, List<string> divergencias)
        {
            // O detector entrega quanto da parede a laje cobre, não onde: compara o trecho coberto e a faixa de altura.
            var a = mestra.OrderBy(x => x.BaseCm).ThenBy(x => x.FimCm - x.InicioCm).ToList();
            var b = membro.OrderBy(x => x.BaseCm).ThenBy(x => x.FimCm - x.InicioCm).ToList();
            var iguais = a.Count == b.Count && a.Zip(b).All(p =>
                Igual(p.First.FimCm - p.First.InicioCm, p.Second.FimCm - p.Second.InicioCm) &&
                Igual(p.First.BaseCm, p.Second.BaseCm) && Igual(p.First.TopoCm, p.Second.TopoCm));
            if (!iguais)
                divergencias.Add($"Interferências (lajes/patamares) diferentes: {b.Count} (no grupo {a.Count}).");
        }

        public static bool Igual(double a, double b) => Math.Abs(a - b) <= ToleranciaCm + Folga;

        private static string Cm(double valor) => valor.ToString("0.#", CultureInfo.GetCultureInfo("pt-BR")) + " cm";
    }
}
