namespace JFSForge.Core.Elevacoes
{
    /// <summary>
    /// Paredes alinhadas representadas por uma só elevação. A parede de referência é a que define o lado e a posição do
    /// marcador; as outras são as conexões. Uma elevação criada para uma parede sozinha é um conjunto de uma parede.
    /// Os números são ElementId (Value) do Revit.
    /// </summary>
    public sealed class ConjuntoDeElevacao
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");

        /// <summary>Parede que define o lado e a posição do marcador.</summary>
        public long ParedeDeReferencia { get; set; }

        /// <summary>Todas as paredes do conjunto, a referência primeiro.</summary>
        public List<long> Paredes { get; set; } = new();

        /// <summary>A vista de elevação (ViewSection) vinculada; null se ainda não há elevação.</summary>
        public long? Elevacao { get; set; }
    }

    /// <summary>Margens do crop em volta dos elementos das paredes, em centímetros.</summary>
    public sealed class MargensDoCrop
    {
        public double LateralCm { get; set; } = 80;
        public double SuperiorCm { get; set; } = 100;
        public double InferiorCm { get; set; } = 100;
    }

    /// <summary>Prefixo da numeração das elevações por tipo de parede (nome do tipo da parede de referência).</summary>
    public static class PrefixosPorTipo
    {
        public const string Padrao = "PAR";
        public const string Platibanda = "PLAT";

        /// <summary>Prefixo de fábrica: tipos com "Platibanda" no nome → PLAT; os demais → PAR.</summary>
        public static string DeFabrica(string tipo) =>
            tipo.Contains("platibanda", StringComparison.OrdinalIgnoreCase) ? Platibanda : Padrao;
    }

    /// <summary>Parede escolhida que já está em outro conjunto.</summary>
    public sealed record ConflitoDeConexao(long Parede, ConjuntoDeElevacao Conjunto)
    {
        /// <summary>É a referência do outro conjunto (senão, é uma conexão dele).</summary>
        public bool EhReferencia => Conjunto.ParedeDeReferencia == Parede;
    }

    /// <summary>
    /// Tudo o que o projeto guarda sobre as elevações do plugin: os conjuntos (paredes ↔ elevação) e as margens do crop.
    /// Regra: cada parede pertence a no máximo um conjunto, e cada elevação a no máximo um.
    /// </summary>
    public sealed class DadosDasElevacoes
    {
        public int Versao { get; set; } = 1;
        public List<ConjuntoDeElevacao> Conjuntos { get; set; } = new();
        public MargensDoCrop Margens { get; set; } = new();

        /// <summary>Prefixos escolhidos pelo usuário, por nome do tipo de parede. Tipo ausente usa o de fábrica.</summary>
        public Dictionary<string, string> Prefixos { get; set; } = new();

        /// <summary>
        /// Categorias de parede pelo comentário de tipo (de fábrica: Estrutural incluída, Vedação fora). Só as paredes de
        /// categorias incluídas entram no Gerenciador; parede sem categoria fica de fora.
        /// </summary>
        public List<CategoriaDeParede> Categorias { get; set; } = CategoriasDeParede.DeFabrica();

        /// <summary>A categoria do comentário de tipo da parede; null se nenhuma procura esse comentário.</summary>
        public CategoriaDeParede? CategoriaDoComentario(string? comentario) => CategoriasDeParede.Da(Categorias, comentario);

        /// <summary>A parede com este comentário de tipo entra no Gerenciador (a categoria dela está incluída).</summary>
        public bool Inclui(string? comentario) => CategoriaDoComentario(comentario)?.Incluir == true;

        public string PrefixoDoTipo(string tipo) =>
            Prefixos.TryGetValue(tipo, out var prefixo) && !string.IsNullOrWhiteSpace(prefixo)
                ? prefixo.Trim()
                : PrefixosPorTipo.DeFabrica(tipo);

        /// <summary>
        /// Paredes escolhidas que já estão em outro conjunto (fora de <paramref name="conjuntoDaOperacao"/>), na ordem em
        /// que foram escolhidas.
        /// </summary>
        public List<ConflitoDeConexao> Conflitos(IEnumerable<long> paredes, string? conjuntoDaOperacao = null) =>
            paredes.Distinct()
                .Select(parede => (Parede: parede, Conjunto: ConjuntoDaParede(parede)))
                .Where(item => item.Conjunto != null && item.Conjunto.Id != conjuntoDaOperacao)
                .Select(item => new ConflitoDeConexao(item.Parede, item.Conjunto!))
                .ToList();

        /// <summary>
        /// Conjuntos (fora de <paramref name="conjuntoDaOperacao"/>) que ficam sem nenhuma parede se estas saírem deles —
        /// e são desfeitos. A elevação de um deles fica no modelo sem vínculo, a menos que seja apagada.
        /// </summary>
        public List<ConjuntoDeElevacao> ConjuntosQueEsvaziam(IEnumerable<long> saindo, string? conjuntoDaOperacao = null)
        {
            var saem = saindo.ToHashSet();
            return Conjuntos
                .Where(conjunto => conjunto.Id != conjuntoDaOperacao && conjunto.Paredes.Count > 0 && conjunto.Paredes.All(saem.Contains))
                .ToList();
        }

        public ConjuntoDeElevacao? ConjuntoDaParede(long parede) =>
            Conjuntos.FirstOrDefault(conjunto => conjunto.Paredes.Contains(parede));

        public ConjuntoDeElevacao? ConjuntoDaElevacao(long elevacao) =>
            Conjuntos.FirstOrDefault(conjunto => conjunto.Elevacao == elevacao);

        /// <summary>
        /// Conjuntos com elevação cuja parede de referência está entre as apagadas: a elevação ficou sem a parede que a
        /// define (perguntar se apaga a elevação ou vincula outra parede).
        /// </summary>
        public List<ConjuntoDeElevacao> QuePerderamAReferencia(IEnumerable<long> apagadas)
        {
            var saem = apagadas.ToHashSet();
            return Conjuntos.Where(conjunto => conjunto.Elevacao != null && saem.Contains(conjunto.ParedeDeReferencia)).ToList();
        }

        public ConjuntoDeElevacao? Conjunto(string id) =>
            Conjuntos.FirstOrDefault(conjunto => conjunto.Id == id);

        /// <summary>
        /// Cria um conjunto com a referência e as conexões. As paredes saem dos conjuntos em que estavam (um conjunto que
        /// perde a referência passa a usar a primeira parede que sobrou; um que fica vazio é desfeito). Se a elevação já
        /// era de outro conjunto, ela passa para este.
        /// </summary>
        public ConjuntoDeElevacao Criar(long referencia, IEnumerable<long> conexoes, long? elevacao = null)
        {
            var paredes = new List<long> { referencia };
            paredes.AddRange(conexoes.Where(parede => parede != referencia).Distinct());

            foreach (var parede in paredes)
                TirarDosConjuntos(parede);
            if (elevacao is { } vista)
                Desvincular(vista);

            var conjunto = new ConjuntoDeElevacao { ParedeDeReferencia = referencia, Paredes = paredes, Elevacao = elevacao };
            Conjuntos.Add(conjunto);
            return conjunto;
        }

        /// <summary>Acrescenta paredes a um conjunto existente (tirando-as de onde estavam).</summary>
        public void AdicionarParedes(ConjuntoDeElevacao conjunto, IEnumerable<long> paredes)
        {
            foreach (var parede in paredes.Distinct().Where(parede => !conjunto.Paredes.Contains(parede)).ToList())
            {
                TirarDosConjuntos(parede);
                conjunto.Paredes.Add(parede);
            }
        }

        /// <summary>Tira uma parede do conjunto; a referência não sai (para trocar a referência, refaça o conjunto).</summary>
        public bool RemoverParede(ConjuntoDeElevacao conjunto, long parede) =>
            parede != conjunto.ParedeDeReferencia && conjunto.Paredes.Remove(parede);

        /// <summary>Vincula a elevação ao conjunto (soltando-a de outro conjunto que a tivesse).</summary>
        public void Vincular(ConjuntoDeElevacao conjunto, long elevacao)
        {
            Desvincular(elevacao);
            conjunto.Elevacao = elevacao;
        }

        public void Remover(ConjuntoDeElevacao conjunto) => Conjuntos.Remove(conjunto);

        private void Desvincular(long elevacao)
        {
            foreach (var conjunto in Conjuntos.Where(conjunto => conjunto.Elevacao == elevacao))
                conjunto.Elevacao = null;
        }

        private void TirarDosConjuntos(long parede)
        {
            foreach (var conjunto in Conjuntos.Where(conjunto => conjunto.Paredes.Contains(parede)).ToList())
            {
                conjunto.Paredes.Remove(parede);
                if (conjunto.Paredes.Count == 0)
                {
                    Conjuntos.Remove(conjunto);
                    continue;
                }

                if (conjunto.ParedeDeReferencia == parede)
                    conjunto.ParedeDeReferencia = conjunto.Paredes[0];
            }
        }
    }
}
