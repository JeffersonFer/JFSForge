namespace JFSForge.Core.Elevacoes
{
    /// <summary>
    /// O que falta resolver nas elevações do projeto. VinculosQuebrados: conjuntos com parede ou elevação excluída.
    /// Vinculaveis: elevações sem vínculo que mostram uma parede ainda sem elevação (o Vincular liga sozinho).
    /// SemVinculo: todas as elevações de parede sem vínculo (as vinculáveis incluídas). QueFaltam: elevações que o Criar
    /// todas faria (paredes das categorias incluídas sem elevação).
    /// </summary>
    public sealed record PendenciasDasElevacoes(int VinculosQuebrados, int Vinculaveis, int SemVinculo, int QueFaltam);

    /// <summary>
    /// Ordem das ações em massa das elevações: Limpar → Vincular → Criar todas → Renumerar (Ajustar crops não depende de
    /// nada). Cada função diz por que a ação ainda não pode rodar — o passo anterior que falta —, ou null se pode.
    /// <list type="bullet">
    /// <item>Vincular espera a limpeza: a elevação de um conjunto que perdeu a referência só fica livre para vincular
    /// depois dela.</item>
    /// <item>Criar todas espera a limpeza (paredes presas a conjunto quebrado não ganhariam elevação) e o Vincular (a
    /// parede que já tem elevação sem vínculo ganharia uma duplicada).</item>
    /// <item>Renumerar espera tudo resolvido: nenhuma elevação sem parede e nenhuma parede incluída sem elevação —
    /// senão a numeração muda quando elas forem resolvidas.</item>
    /// </list>
    /// </summary>
    public static class EtapasDasElevacoes
    {
        public static string? BloqueioDeVincular(PendenciasDasElevacoes pendencias) =>
            pendencias.VinculosQuebrados > 0
                ? $"Limpe antes: {pendencias.VinculosQuebrados} vínculo(s) com elemento excluído (elevações cuja parede foi apagada só ficam livres depois)."
                : null;

        public static string? BloqueioDeCriarTodas(PendenciasDasElevacoes pendencias) =>
            BloqueioDeVincular(pendencias)
            ?? (pendencias.Vinculaveis > 0
                ? $"Vincule antes: {pendencias.Vinculaveis} elevação(ões) sem vínculo mostram paredes que ganhariam uma elevação duplicada."
                : null);

        public static string? BloqueioDeRenumerar(PendenciasDasElevacoes pendencias) =>
            BloqueioDeCriarTodas(pendencias)
            ?? (pendencias.QueFaltam > 0
                ? $"Crie antes as {pendencias.QueFaltam} elevação(ões) que faltam: senão a numeração muda quando elas forem criadas."
                : null)
            ?? (pendencias.SemVinculo > 0
                ? $"{pendencias.SemVinculo} elevação(ões) sem parede: vincule uma parede ou apague cada uma (na lista) antes de renumerar."
                : null);
    }
}
