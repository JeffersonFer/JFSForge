namespace JFSForge.Core.PrimeiraFiada.Completar
{
    /// <summary>Uma parede no card (o nome é o que o usuário vê).</summary>
    public sealed record ParedeDoCard(string Id, string Nome);

    /// <summary>
    /// O que a janela "Completar fiadas" mostra de um grupo de paredes de mesma altura (D19). É o contrato com o
    /// TypeScript (pages/CompletarFiadas/tipos.ts); o teste da janela confere que os dois lados têm os mesmos campos.
    /// </summary>
    public sealed record CardDeAltura(
        string Id,
        double AlturaCm,
        IReadOnlyList<ParedeDoCard> Paredes,
        int FiadasInteiras,
        double SobraCm,
        FiadaEspecial? Especial,
        string? Problema,
        IReadOnlyList<int> Posicoes,
        int? PosicaoSugerida,
        bool TemAberturas)
    {
        /// <param name="temAberturas">A parede tem porta ou janela (para lembrar do compatibilizador).</param>
        /// <param name="nome">Nome da parede para o usuário (padrão: o id).</param>
        public static CardDeAltura De(GrupoDeAltura grupo, Func<string, bool> temAberturas, Func<string, string>? nome = null)
            => new(grupo.Id,
                   grupo.AlturaCm,
                   grupo.Paredes.Select(id => new ParedeDoCard(id, nome?.Invoke(id) ?? id)).ToList(),
                   grupo.Calculo.FiadasInteiras,
                   grupo.Calculo.SobraCm,
                   grupo.Calculo.Especial,
                   grupo.Calculo.Problema,
                   grupo.Calculo.PosicoesDaEspecial,
                   grupo.Calculo.PosicaoSugerida,
                   grupo.Paredes.Any(temAberturas));
    }
}
