namespace JFSForge.Core.Agrupador
{
    /// <summary>G6: estado de uma parede no agrupador (recalculado, nunca gravado).</summary>
    public enum EstadoDaParede { Unica, Mestra, Membro, Divergente, Desagrupada }

    /// <summary>
    /// Uma parede de uma família como a fonte a entrega. <paramref name="Espelhada"/> e <paramref name="Sentido"/> são em
    /// relação ao tipo do grupo (o que a instância fez com o original); a relação mestra ↔ membro sai da combinação.
    /// <paramref name="OrdemDeTrabalho"/> = quando a parede recebeu a 1ª fiada (menor = antes); null = ainda sem blocos.
    /// </summary>
    public sealed record ParedeDaFamilia(
        string Id, AssinaturaDaParede Assinatura, bool Espelhada = false, Sentido Sentido = Sentido.Mesmo, long? OrdemDeTrabalho = null);

    /// <summary>Uma parede avaliada: estado e, contra a mestra, sentido/espelho relativos e o que diverge.</summary>
    public sealed record ParedeAvaliada(
        string Id, EstadoDaParede Estado, Sentido Sentido, bool Espelhada, IReadOnlyList<string> Divergencias);

    /// <summary>Família avaliada. <see cref="Bloqueada"/>: algum membro diverge → nada é editado até o usuário resolver (G12).</summary>
    public sealed record FamiliaAvaliada(string Id, string MestraId, double ComprimentoCm, IReadOnlyList<ParedeAvaliada> Paredes)
    {
        public bool Bloqueada => Paredes.Any(p => p.Estado == EstadoDaParede.Divergente);

        /// <summary>Grupo sem repetições: a parede é tratada como única (G6) e não há família de verdade.</summary>
        public bool SemRepeticoes => Paredes.Count <= 1;

        public ParedeAvaliada? Parede(string id) => Paredes.FirstOrDefault(p => p.Id == id);

        public IEnumerable<ParedeAvaliada> Divergentes => Paredes.Where(p => p.Estado == EstadoDaParede.Divergente);

        /// <summary>
        /// Sem mestra fixa (decisão 09/12): a referência é a instância editada por último na rodada. Devolve a mesma
        /// família vista a partir de <paramref name="paredeId"/>: ela vira a origem e sentido/espelho dos outros são
        /// recalculados em relação a ela (composição: relativo à antiga XOR a antiga relativa à nova). Divergência fica.
        /// </summary>
        public FamiliaAvaliada ComReferencia(string paredeId)
        {
            var nova = Parede(paredeId) ?? throw new ArgumentException($"A parede {paredeId} não é da família {Id}.", nameof(paredeId));
            if (paredeId == MestraId)
                return this;
            var paredes = Paredes.Select(p => p.Id == paredeId
                ? p with { Estado = EstadoDaParede.Mestra, Sentido = Sentido.Mesmo, Espelhada = false }
                : p with
                {
                    Estado = p.Estado == EstadoDaParede.Divergente ? EstadoDaParede.Divergente : EstadoDaParede.Membro,
                    Sentido = p.Sentido == nova.Sentido ? Sentido.Mesmo : Sentido.Invertido,
                    Espelhada = p.Espelhada != nova.Espelhada,
                }).ToList();
            return this with { MestraId = paredeId, Paredes = paredes };
        }
    }

    /// <summary>
    /// G6/G7/G12: decide a mestra e o estado de cada parede de uma família. Não conserta nada: divergência bloqueia a
    /// família e o usuário resolve (desagrupar ou tornar grupo próprio). Não existe subfamília.
    /// </summary>
    public static class AvaliadorDeFamilia
    {
        public static FamiliaAvaliada Avaliar(string familiaId, IReadOnlyList<ParedeDaFamilia> paredes, string? mestraGravada)
        {
            if (paredes.Count == 0)
                throw new ArgumentException("Família sem paredes.", nameof(paredes));

            var mestra = EscolherMestra(paredes, mestraGravada);
            if (paredes.Count == 1)
                return new FamiliaAvaliada(familiaId, mestra.Id, mestra.Assinatura.ComprimentoCm,
                    new[] { new ParedeAvaliada(mestra.Id, EstadoDaParede.Unica, Sentido.Mesmo, false, Array.Empty<string>()) });

            var avaliadas = paredes.Select(parede =>
            {
                if (parede.Id == mestra.Id)
                    return new ParedeAvaliada(parede.Id, EstadoDaParede.Mestra, Sentido.Mesmo, false, Array.Empty<string>());

                var sentido = parede.Sentido == mestra.Sentido ? Sentido.Mesmo : Sentido.Invertido;
                var espelhada = parede.Espelhada != mestra.Espelhada;
                var comparacao = ComparadorDeAssinaturas.Comparar(mestra.Assinatura, parede.Assinatura, sentido);
                return new ParedeAvaliada(parede.Id, comparacao.Iguais ? EstadoDaParede.Membro : EstadoDaParede.Divergente,
                    sentido, espelhada, comparacao.Divergencias);
            }).ToList();

            return new FamiliaAvaliada(familiaId, mestra.Id, mestra.Assinatura.ComprimentoCm, avaliadas);
        }

        /// <summary>
        /// G7: a mestra gravada, se ainda está na família; senão a primeira trabalhada; senão a primeira da lista.
        /// </summary>
        public static ParedeDaFamilia EscolherMestra(IReadOnlyList<ParedeDaFamilia> paredes, string? mestraGravada) =>
            paredes.FirstOrDefault(p => p.Id == mestraGravada)
            ?? paredes.Where(p => p.OrdemDeTrabalho is not null).OrderBy(p => p.OrdemDeTrabalho).FirstOrDefault()
            ?? paredes[0];

        /// <summary>G7: o usuário só troca a mestra por um membro válido de uma família não bloqueada.</summary>
        public static string? PodeSerMestra(FamiliaAvaliada familia, string paredeId)
        {
            if (familia.Bloqueada)
                return "A família tem membro divergente: resolva o grupo antes de trocar a mestra.";
            return familia.Parede(paredeId)?.Estado switch
            {
                EstadoDaParede.Mestra => "Esta parede já é a mestra.",
                EstadoDaParede.Membro => null,
                _ => "Só um membro da família pode virar mestra.",
            };
        }
    }
}
