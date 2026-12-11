namespace JFSForge.Core.Agrupador
{
    /// <summary>
    /// O que uma ferramenta mudou numa parede (G9.2): os nós onde a mudança chegou (posição ao longo da parede, cm).
    /// Sem nós = mudança só no meio da parede (ex.: aço, verga), que não atravessa para as vizinhas.
    /// </summary>
    public sealed record AlteracaoDeParede(string ParedeId, IReadOnlyList<double> NosAfetadosCm)
    {
        public AlteracaoDeParede(string paredeId, params double[] nosAfetadosCm) : this(paredeId, (IReadOnlyList<double>)nosAfetadosCm) { }
    }

    /// <summary>Uma parede que a ferramenta precisa refazer (G9.3) nos nós dados, com as vizinhas como restrição.</summary>
    public sealed record ParedeParaReprocessar(string ParedeId, IReadOnlyList<double> NosCm, string Motivo);

    /// <summary>
    /// Resultado do planejamento (G10), calculado inteiro antes de tocar o Revit. Ordem de execução: reprocessar na
    /// ordem dada; depois replicar cada família (a mestra já está final). Bloqueada = nada é aplicado.
    /// </summary>
    public sealed record PlanoDePropagacao(
        IReadOnlyList<ParedeParaReprocessar> Reprocessar,
        IReadOnlyList<string> FamiliasParaReplicar,
        IReadOnlyList<string> Alcance,
        IReadOnlyList<string> Bloqueios)
    {
        public bool Bloqueado => Bloqueios.Count > 0;

        /// <summary>O que o OK faz sem bloquear, mas que o usuário precisa saber (ex.: instância sobrescrita pela última editada).</summary>
        public IReadOnlyList<string> Avisos { get; init; } = Array.Empty<string>();
    }

    /// <summary>
    /// G10: a partir do que a ferramenta mudou, decide o que replicar e o que reprocessar, seguindo a cadeia pelos nós.
    ///
    /// Regras:
    /// - Mudança numa família vai para a mestra (membro nunca é a origem) e é replicada em todos os membros.
    /// - Em cada membro, no nó correspondente a um nó mudado: se a vizinha do membro é a "imagem" da vizinha da mestra
    ///   (mesma família, mesmo nó), ela acompanha sozinha; senão (parede única, outra família, nó diferente) ela é
    ///   reprocessada — na mestra dela, se for de uma família, que por sua vez replica e continua a cadeia.
    /// - Reprocessar uma parede mantém as vizinhas fixas (D5): a cadeia só anda pelos membros replicados.
    /// - Duas instâncias da mesma família editadas na rodada: a última vence (é a mestra); a outra, se a edição dela não
    ///   mexeu em nós, é só sobrescrita pela replicação — vira aviso, não bloqueio.
    /// - Família com divergente no caminho = bloqueio (G12): o código não propaga divergência; o usuário resolve.
    /// - Cada nó é visitado uma vez (sem laço); um limite de passos protege contra cadeias que não convergem.
    /// </summary>
    public static class CadeiaDePropagacao
    {
        public const double ToleranciaDeNoCm = 1.0;
        public const int LimiteDePassos = 2000;

        private sealed record Evento(string ParedeId, double PosicaoCm, bool JaFeito, string Motivo);

        public static PlanoDePropagacao Planejar(
            IReadOnlyList<FamiliaAvaliada> familias,
            IReadOnlyDictionary<string, IReadOnlyList<NoDaParede>> nosPorParede,
            IReadOnlyList<AlteracaoDeParede> alteracoes,
            Func<string, string>? nomeDaParede = null)
        {
            var nome = nomeDaParede ?? (id => $"parede {id}");
            var familiaDe = new Dictionary<string, (FamiliaAvaliada Familia, ParedeAvaliada Parede)>();
            foreach (var familia in familias.Where(f => !f.SemRepeticoes))
                foreach (var parede in familia.Paredes)
                    familiaDe[parede.Id] = (familia, parede);

            var reprocessar = new List<(string Parede, List<double> Nos, string Motivo)>();
            var replicar = new List<string>();
            var alcance = new List<string>();
            var bloqueios = new List<string>();
            var avisos = new List<string>();
            var visitados = new HashSet<(string, double)>();
            var fila = new Queue<Evento>();

            void Alcancar(string id) { if (!alcance.Contains(id)) alcance.Add(id); }

            // Membro → mestra da família (posição convertida); parede única fica como está.
            (string Id, double Posicao, FamiliaAvaliada? Familia) NaOrigem(string paredeId, double posicaoCm)
            {
                if (!familiaDe.TryGetValue(paredeId, out var f))
                    return (paredeId, posicaoCm, null);
                return (f.Familia.MestraId, NaOutra(f.Familia, f.Parede, posicaoCm), f.Familia);
            }

            bool Bloquear(FamiliaAvaliada familia)
            {
                if (!familia.Bloqueada)
                    return false;
                var mensagem = $"Família {familia.Id}: membro divergente ({string.Join(", ", familia.Divergentes.Select(d => nome(d.Id)))}). Resolva o grupo antes de editar.";
                if (!bloqueios.Contains(mensagem))
                    bloqueios.Add(mensagem);
                return true;
            }

            void Replicar(FamiliaAvaliada familia)
            {
                if (!replicar.Contains(familia.Id))
                    replicar.Add(familia.Id);
                foreach (var parede in familia.Paredes)
                    Alcancar(parede.Id);
            }

            // ── Entrada: o que a ferramenta já fez ──
            foreach (var alteracao in alteracoes)
            {
                Alcancar(alteracao.ParedeId);
                if (!familiaDe.TryGetValue(alteracao.ParedeId, out var f))
                {
                    foreach (var no in alteracao.NosAfetadosCm)
                        fila.Enqueue(new Evento(alteracao.ParedeId, no, JaFeito: true, "Editada pela ferramenta"));
                    continue;
                }

                if (Bloquear(f.Familia))
                    continue;
                Replicar(f.Familia);

                var naMestra = f.Parede.Estado == EstadoDaParede.Mestra;
                if (!naMestra && alteracao.NosAfetadosCm.Count == 0)
                {
                    // Última vence: a mestra é a última editada; esta instância recebe a cópia dela.
                    avisos.Add($"{nome(alteracao.ParedeId)} será sobrescrita por {nome(f.Familia.MestraId)} (grupo {f.Familia.Id}): as duas foram editadas nesta rodada e a última vence.");
                    continue;
                }
                foreach (var no in alteracao.NosAfetadosCm)
                {
                    // Vizinha que a ferramenta mexeu e que é membro: a mudança precisa nascer na mestra dela.
                    var origem = NaOrigem(alteracao.ParedeId, no);
                    fila.Enqueue(new Evento(origem.Id, origem.Posicao, JaFeito: naMestra,
                        naMestra ? "Editada pela ferramenta" : $"Nó mexido em {nome(alteracao.ParedeId)}"));
                }
            }

            // ── Cadeia ──
            var passos = 0;
            while (fila.Count > 0 && bloqueios.Count == 0)
            {
                if (++passos > LimiteDePassos)
                {
                    bloqueios.Add("A cadeia de alterações não convergiu (limite de passos). Revise os grupos envolvidos.");
                    break;
                }

                var evento = fila.Dequeue();
                if (!visitados.Add((evento.ParedeId, Math.Round(evento.PosicaoCm, 1))))
                    continue;
                Alcancar(evento.ParedeId);

                familiaDe.TryGetValue(evento.ParedeId, out var f);
                if (f.Familia is not null && Bloquear(f.Familia))
                    break;

                if (!evento.JaFeito)
                    AcrescentarReprocesso(reprocessar, evento.ParedeId, evento.PosicaoCm, evento.Motivo);

                if (f.Familia is null)
                    continue; // parede única: refeita com as vizinhas fixas, a cadeia não passa dela

                Replicar(f.Familia);
                var noNaMestra = NoEm(nosPorParede, evento.ParedeId, evento.PosicaoCm);

                var vizinhasDaMestra = noNaMestra?.ListaDeVizinhas ?? Array.Empty<VizinhaNoNo>();
                foreach (var membro in f.Familia.Paredes.Where(p => p.Id != evento.ParedeId))
                {
                    var noNoMembro = NoEm(nosPorParede, membro.Id, NaOutra(f.Familia, membro, evento.PosicaoCm));
                    foreach (var vizinha in noNoMembro?.ListaDeVizinhas ?? Array.Empty<VizinhaNoNo>())
                    {
                        if (vizinhasDaMestra.Any(v => SaoImagens(v.ParedeId, v.PosicaoCm, vizinha.ParedeId, vizinha.PosicaoCm)))
                            continue; // a vizinha acompanha pela própria família

                        var origem = NaOrigem(vizinha.ParedeId, vizinha.PosicaoCm);
                        if (origem.Familia is not null && Bloquear(origem.Familia))
                            break;
                        var motivo = vizinha.ParedeId == origem.Id
                            ? $"Vizinha de {nome(membro.Id)} (grupo {f.Familia.Id})"
                            : $"{nome(vizinha.ParedeId)}, vizinha de {nome(membro.Id)} (grupo {f.Familia.Id}) — refeita em {nome(origem.Id)}";
                        fila.Enqueue(new Evento(origem.Id, origem.Posicao, JaFeito: false, motivo));
                    }
                }
            }

            // Família bloqueada = nada é aplicado.
            if (bloqueios.Count > 0)
                return new PlanoDePropagacao(Array.Empty<ParedeParaReprocessar>(), Array.Empty<string>(), alcance, bloqueios);

            return new PlanoDePropagacao(
                reprocessar.Select(r => new ParedeParaReprocessar(r.Parede, r.Nos, r.Motivo)).ToList(),
                replicar, alcance, bloqueios) { Avisos = avisos };

            // Duas vizinhas são "imagens" quando são da mesma família e o nó cai no mesmo ponto da mestra dela.
            bool SaoImagens(string a, double posicaoEmA, string b, double posicaoEmB)
            {
                if (!familiaDe.TryGetValue(a, out var fa) || !familiaDe.TryGetValue(b, out var fb) || fa.Familia.Id != fb.Familia.Id)
                    return false;
                return Math.Abs(NaOutra(fa.Familia, fa.Parede, posicaoEmA) - NaOutra(fb.Familia, fb.Parede, posicaoEmB)) <= ToleranciaDeNoCm;
            }
        }

        /// <summary>Posição ao longo da mestra ↔ ao longo do membro (a conversão é a mesma nos dois sentidos).</summary>
        private static double NaOutra(FamiliaAvaliada familia, ParedeAvaliada parede, double posicaoCm) =>
            parede.Sentido == Sentido.Invertido ? familia.ComprimentoCm - posicaoCm : posicaoCm;

        private static NoDaParede? NoEm(IReadOnlyDictionary<string, IReadOnlyList<NoDaParede>> nos, string paredeId, double posicaoCm) =>
            nos.TryGetValue(paredeId, out var lista)
                ? lista.Where(n => Math.Abs(n.PosicaoCm - posicaoCm) <= ToleranciaDeNoCm)
                       .OrderBy(n => Math.Abs(n.PosicaoCm - posicaoCm)).FirstOrDefault()
                : null;

        private static void AcrescentarReprocesso(List<(string Parede, List<double> Nos, string Motivo)> lista, string parede, double no, string motivo)
        {
            var existente = lista.FirstOrDefault(r => r.Parede == parede);
            if (existente.Parede is null)
                lista.Add((parede, new List<double> { no }, motivo));
            else if (!existente.Nos.Any(n => Math.Abs(n - no) <= ToleranciaDeNoCm))
                existente.Nos.Add(no);
        }
    }
}
