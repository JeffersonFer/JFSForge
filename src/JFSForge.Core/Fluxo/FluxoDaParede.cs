namespace JFSForge.Core.Fluxo
{
    /// <summary>Etapas de uma parede completa (docs/agrupador.md, G16), na ordem do trabalho.</summary>
    public enum EtapaDaParede
    {
        /// <summary>1ª/2ª fiada, inclusive a edição de nós.</summary>
        Fiadas = 0,
        Completar = 1,
        Compatibilizar = 2,
        Armar = 3,
    }

    /// <summary>
    /// Etapas feitas por parede, gravadas no projeto (chave = UniqueId da parede). Vale com ou sem agrupador.
    /// Parede ausente = nenhuma etapa registrada (projeto antigo ou parede nova).
    /// </summary>
    public sealed class DadosDoFluxo
    {
        public int Versao { get; set; } = 1;
        public Dictionary<string, List<EtapaDaParede>> Paredes { get; set; } = new();

        public IReadOnlyList<EtapaDaParede> Etapas(string parede) =>
            Paredes.TryGetValue(parede, out var feitas) ? feitas : Array.Empty<EtapaDaParede>();

        /// <summary>A ferramenta da <paramref name="etapa"/> rodou nestas paredes (reabre as seguintes).</summary>
        public void Concluir(IEnumerable<string> paredes, EtapaDaParede etapa)
        {
            foreach (var parede in paredes)
                Paredes[parede] = FluxoDaParede.Concluir(Etapas(parede), etapa).ToList();
        }

        /// <summary>Limpar parede: o fluxo volta ao zero.</summary>
        public void Zerar(IEnumerable<string> paredes)
        {
            foreach (var parede in paredes)
                Paredes.Remove(parede);
        }

        /// <summary>Limpar aço: volta para a etapa armar (as anteriores continuam feitas).</summary>
        public void TirarAco(IEnumerable<string> paredes)
        {
            foreach (var parede in paredes)
                if (Paredes.TryGetValue(parede, out var feitas))
                    feitas.Remove(EtapaDaParede.Armar);
        }
    }

    /// <summary>
    /// Regras do fluxo da parede (G16): refazer uma etapa reabre todas as seguintes; limpar parede zera; limpar aço volta
    /// para armar. Não bloqueia nada — só diz o que está feito e o que falta.
    /// </summary>
    public static class FluxoDaParede
    {
        public static readonly IReadOnlyList<EtapaDaParede> Ordem =
            new[] { EtapaDaParede.Fiadas, EtapaDaParede.Completar, EtapaDaParede.Compatibilizar, EtapaDaParede.Armar };

        /// <summary>Etapas feitas depois de rodar <paramref name="etapa"/>: as anteriores ficam, ela entra, as seguintes reabrem.</summary>
        public static IReadOnlyList<EtapaDaParede> Concluir(IEnumerable<EtapaDaParede> feitas, EtapaDaParede etapa) =>
            feitas.Where(e => e < etapa).Append(etapa).Distinct().OrderBy(e => e).ToList();

        public static IReadOnlyList<EtapaDaParede> Pendentes(IEnumerable<EtapaDaParede> feitas)
        {
            var conjunto = feitas.ToHashSet();
            return Ordem.Where(e => !conjunto.Contains(e)).ToList();
        }

        public static bool Finalizada(IEnumerable<EtapaDaParede> feitas) => Pendentes(feitas).Count == 0;

        /// <summary>"Falta: completar → compatibilizar → armar"; null se a parede está finalizada.</summary>
        public static string? DescreverPendencias(IEnumerable<EtapaDaParede> feitas)
        {
            var pendentes = Pendentes(feitas);
            return pendentes.Count == 0 ? null : "Falta: " + string.Join(" → ", pendentes.Select(Nome));
        }

        public static string Nome(EtapaDaParede etapa) => etapa switch
        {
            EtapaDaParede.Fiadas => "fiadas",
            EtapaDaParede.Completar => "completar",
            EtapaDaParede.Compatibilizar => "compatibilizar",
            EtapaDaParede.Armar => "armar",
            _ => etapa.ToString(),
        };
    }
}
