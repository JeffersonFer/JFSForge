using Autodesk.Revit.DB;
using JFSForge.Revit.Services.Elevacoes;
using JFSForge.Core.Agrupador;
using JFSForge.Core.PrimeiraFiada.Completar;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Existentes;
using JFSForge.Core.PrimeiraFiada.Nos;
using JFSForge.Revit.Domain;
using JFSForge.Revit.Services.PrimeiraFiada;

namespace JFSForge.Revit.Services.Agrupador
{
    /// <summary>Uma família lida do modelo: a avaliação do Core e de onde ela veio no Revit.</summary>
    internal sealed record FamiliaLida(FamiliaAvaliada Avaliada, GroupType Tipo, IReadOnlyDictionary<string, Group> GrupoDaParede)
    {
        public string Nome => Tipo.Name;
    }

    /// <summary>Tudo o que a leitura do agrupador produz. Ids de parede = ElementId em texto (como no Core da 1ª fiada).</summary>
    internal sealed class LeituraDoAgrupador
    {
        public List<FamiliaLida> Familias { get; } = new();

        /// <summary>Nós de todas as paredes lidas (famílias e vizinhas), com as vizinhas de cada nó — entrada da cadeia.</summary>
        public Dictionary<string, IReadOnlyList<NoDaParede>> Nos { get; } = new();

        /// <summary>Grupos que não servem de fonte (G2.4), com o motivo.</summary>
        public List<string> GruposIgnorados { get; } = new();

        public List<string> Avisos { get; } = new();

        public FamiliaLida? DaParede(string paredeId) =>
            Familias.FirstOrDefault(f => f.Avaliada.Parede(paredeId) is not null);

        /// <summary>Famílias de verdade (com repetição); grupo sem repetição = parede única.</summary>
        public IEnumerable<FamiliaLida> ComRepeticao => Familias.Where(f => !f.Avaliada.SemRepeticoes);
    }

    /// <summary>
    /// Fonte "grupo nativo" (G3): cada tipo de grupo de modelo com exatamente uma parede estrutural (mais as portas e
    /// janelas dela) é uma família; cada instância é uma parede da família. Monta a assinatura (G4) de cada parede a partir
    /// do modelo real e avalia mestra/membros/divergentes com o Core.
    /// </summary>
    internal static class LeitorDeFamilias
    {
        public static LeituraDoAgrupador Ler(Document documento, ConfiguracaoPrimeiraFiada configuracao, DadosDoAgrupador dados)
        {
            var leitura = new LeituraDoAgrupador();
            var fontes = GruposFonte(documento, leitura.GruposIgnorados);
            if (fontes.Count == 0)
                return leitura;

            var todasAsParedes = fontes.SelectMany(f => f.Value.Select(item => item.Parede)).ToList();
            var paredes = ParedesDoComando.TentarLer(documento, todasAsParedes, configuracao, out var avisos);
            leitura.Avisos.AddRange(avisos);
            if (paredes == null)
                return leitura;

            var grafo = MontadorDeGrafo.Montar(paredes.EixosPorId.Values, configuracao.Tolerancias);
            leitura.Avisos.AddRange(grafo.Avisos);
            var primeiraFiada = paredes.BlocosDaFiada(1);
            var lidasPorId = paredes.Processadas.Concat(paredes.Vizinhas).ToDictionary(p => p.Eixo.Id);

            foreach (var parede in lidasPorId.Keys)
                leitura.Nos[parede] = NosDaParede(grafo, parede, paredes.EixosPorId, primeiraFiada.Todos, configuracao.Tolerancias);

            foreach (var (tipo, instancias) in fontes)
            {
                var paredesDaFamilia = new List<ParedeDaFamilia>();
                var grupoDaParede = new Dictionary<string, Group>();
                AssinaturaDaParede? referencia = null;

                foreach (var (grupo, wall) in instancias)
                {
                    var id = LeitorDeParedes.IdDoEixo(wall);
                    if (!lidasPorId.TryGetValue(id, out var lida))
                    {
                        leitura.Avisos.Add($"Grupo {tipo.Name}: {NomesDasParedes.De(documento, id)} não pôde ser lida; fica fora da família.");
                        continue;
                    }

                    var assinatura = Assinatura(documento, lida, leitura.Nos[id]);
                    // O grupo copia a parede; o sentido relativo sai da própria assinatura (o mesmo, se bater; senão o inverso).
                    referencia ??= assinatura;
                    var sentido = ComparadorDeAssinaturas.Comparar(referencia, assinatura, Sentido.Mesmo).Iguais
                        ? Sentido.Mesmo
                        : ComparadorDeAssinaturas.CompararEmQualquerSentido(referencia, assinatura).Sentido;

                    paredesDaFamilia.Add(new ParedeDaFamilia(id, assinatura, Espelhada(wall), sentido,
                        OrdemDeTrabalho(primeiraFiada, id)));
                    grupoDaParede[id] = grupo;
                }

                if (paredesDaFamilia.Count == 0)
                    continue;

                var mestraGravada = dados.FamiliaDaFonte(tipo.UniqueId)?.MestraId is { } uniqueId
                    ? documento.GetElement(uniqueId) is Wall w ? LeitorDeParedes.IdDoEixo(w) : null
                    : null;
                var avaliada = AvaliadorDeFamilia.Avaliar(tipo.Name, paredesDaFamilia, mestraGravada);
                leitura.Familias.Add(new FamiliaLida(avaliada, tipo, grupoDaParede));
            }

            return leitura;
        }

        /// <summary>
        /// Grupos de modelo por tipo, só os que servem de fonte: exatamente uma parede estrutural e, além dela, só portas e
        /// janelas. Grupo com blocos, grautes ou outros elementos é do "Agrupar elementos" antigo (G1) e fica de fora.
        /// </summary>
        private static Dictionary<GroupType, List<(Group Grupo, Wall Parede)>> GruposFonte(Document documento, List<string> ignorados)
        {
            var fontes = new Dictionary<ElementId, (GroupType Tipo, List<(Group, Wall)> Instancias)>();

            var grupos = new FilteredElementCollector(documento)
                .OfClass(typeof(Group))
                .Cast<Group>()
                .Where(g => g.Category?.Id.Value == (long)BuiltInCategory.OST_IOSModelGroups);

            foreach (var grupo in grupos)
            {
                var membros = grupo.GetMemberIds().Select(documento.GetElement).Where(e => e != null).ToList();
                var paredes = membros.OfType<Wall>().Where(RevitElementoIdentificador.IsParedeEstrutural).ToList();
                var outros = membros.Where(e => !(e is Wall w && paredes.Contains(w)) && !EhAbertura(e)).ToList();

                if (paredes.Count != 1)
                {
                    Ignorar(ignorados, grupo, paredes.Count == 0 ? "não tem parede estrutural" : $"tem {paredes.Count} paredes estruturais");
                    continue;
                }
                if (outros.Count > 0)
                {
                    var categorias = outros
                        .GroupBy(e => e.Category?.Name ?? "sem categoria")
                        .Select(g => $"{g.Count()} {g.Key}");
                    Ignorar(ignorados, grupo, $"tem elementos além da parede e das aberturas ({string.Join(", ", categorias)}) — " +
                                              "o grupo deve ter só a parede; blocos, aço e vergas são replicados pelo agrupador");
                    continue;
                }

                var tipo = grupo.GroupType;
                if (!fontes.TryGetValue(tipo.Id, out var fonte))
                    fontes[tipo.Id] = fonte = (tipo, new List<(Group, Wall)>());
                fonte.Instancias.Add((grupo, paredes[0]));
            }

            return fontes.Values.ToDictionary(f => f.Tipo, f => f.Instancias);
        }

        private static void Ignorar(List<string> ignorados, Group grupo, string motivo)
        {
            var mensagem = $"Grupo \"{grupo.GroupType.Name}\": {motivo}.";
            if (!ignorados.Contains(mensagem))
                ignorados.Add(mensagem);
        }

        private static bool EhAbertura(Element elemento) =>
            elemento is FamilyInstance && elemento.Category?.Id.Value is (long)BuiltInCategory.OST_Doors or (long)BuiltInCategory.OST_Windows;

        /// <summary>
        /// G4 no modelo real: comprimento e aberturas do eixo, altura pela caixa, nós (só se a 1ª fiada amarra) e lajes.
        /// Patamares ficam de fora enquanto o tratamento deles está travado (Completar fiadas).
        /// </summary>
        private static AssinaturaDaParede Assinatura(Document documento, ParedeLida parede, IReadOnlyList<NoDaParede> nos)
        {
            var caixa = parede.Parede.get_BoundingBox(null);
            var alturaCm = caixa == null ? 0 : LeitorDeParedes.EmCentimetros(caixa.Max.Z - caixa.Min.Z);
            var comprimentoCm = parede.Eixo.ComprimentoCm;

            var aberturas = parede.Eixo.Aberturas
                .Select(a => new AberturaNaAssinatura(a.InicioCm, a.FimCm, a.BaseCm, a.TopoCm))
                .ToList();

            var interferencias = DetectorDeInterferencias.Detectar(documento, parede, alturaCm)
                .Where(i => i.Tipo == TipoDeInterferencia.Laje)
                .Select(i => new InterferenciaNaAssinatura(0, i.TrechoParcial ? i.TrechoCobreCm : comprimentoCm, i.BaseCm, i.TopoCm))
                .ToList();

            return new AssinaturaDaParede(comprimentoCm, alturaCm, aberturas, nos, interferencias);
        }

        /// <summary>Nós da parede no grafo: posição, se a 1ª fiada amarra (pelos blocos; null sem blocos) e as vizinhas.</summary>
        private static IReadOnlyList<NoDaParede> NosDaParede(
            GrafoDeNos grafo, string paredeId, IReadOnlyDictionary<string, EixoDeParede> eixos,
            IReadOnlyList<BlocoExistente> blocos, Tolerancias tolerancias)
        {
            var resultado = new List<NoDaParede>();
            foreach (var no in grafo.NosDaParede(paredeId))
            {
                var braco = no.Bracos.First(b => b.ParedeId == paredeId);
                var passam = DecisaoComNoInvertido.ComoEsta(no, eixos, blocos, tolerancias);
                var vizinhas = no.Bracos
                    .Where(b => b.ParedeId != paredeId)
                    .GroupBy(b => b.ParedeId)
                    .Select(g => new VizinhaNoNo(g.Key, g.First().PosicaoNaParedeCm))
                    .ToList();
                resultado.Add(new NoDaParede(braco.PosicaoNaParedeCm, passam?.Contains(paredeId), vizinhas));
            }
            return resultado;
        }

        /// <summary>
        /// Lateralidade da parede (direção × lado de fora): espelhar troca o sinal, girar não. Só a comparação entre duas
        /// paredes importa (o avaliador combina as duas).
        /// </summary>
        private static bool Espelhada(Wall parede)
        {
            if (parede.Location is not LocationCurve { Curve: Line linha })
                return false;
            return linha.Direction.CrossProduct(parede.Orientation).Z < 0;
        }

        /// <summary>G7: o ElementId do bloco mais antigo da 1ª fiada da parede (ids crescem com o tempo); null sem blocos.</summary>
        private static long? OrdemDeTrabalho(BlocosLidos primeiraFiada, string paredeId) =>
            primeiraFiada.PorParede.TryGetValue(paredeId, out var blocos) && blocos.Count > 0
                ? blocos.Select(b => long.TryParse(b.Identificador, out var id) ? id : long.MaxValue).Min()
                : null;
    }
}
