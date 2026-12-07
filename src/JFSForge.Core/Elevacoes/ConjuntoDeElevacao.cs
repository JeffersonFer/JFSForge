namespace JFSForge.Core.Elevacoes
{
    /// <summary>As telas do Gerenciador que têm configurações gravadas (e um "restaurar padrões").</summary>
    public enum TelaComPadroes { Numeracao, Crop, Folhas, Categorias, Detalhes }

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

        /// <summary>Folha inicial, margens e espaçamento das folhas de elevações.</summary>
        public ConfiguracaoDasFolhas Folhas { get; set; } = new();

        /// <summary>Prefixos escolhidos pelo usuário, por nome do tipo de parede. Tipo ausente usa o de fábrica.</summary>
        public Dictionary<string, string> Prefixos { get; set; } = new();

        /// <summary>
        /// Categorias de parede pelo comentário de tipo (de fábrica: Estrutural incluída, Vedação fora). Só as paredes de
        /// categorias incluídas entram no Gerenciador; parede sem categoria fica de fora.
        /// </summary>
        public List<CategoriaDeParede> Categorias { get; set; } = CategoriasDeParede.DeFabrica();

        /// <summary>
        /// Elevações que o usuário marcou como de detalhe ("É detalhe"): feitas para outro fim, não são de parede. Não
        /// aparecem como sem vínculo, não são vinculadas nem travam as etapas, e ficam fora das folhas de elevações.
        /// </summary>
        public List<long> Detalhes { get; set; } = new();

        /// <summary>
        /// Textos que fazem uma elevação ser de detalhe pelo nome: se o nome contém algum (como o "contém" do Revit: sem
        /// diferença de maiúsculas, acentos contam; ver <see cref="RegrasDeDetalhePeloNome"/>), ela é detalhe enquanto se
        /// chamar assim — renomeada, volta a ser uma elevação comum. De fábrica: "detalhe".
        /// </summary>
        public List<string> RegrasDeDetalhe { get; set; } = RegrasDeDetalhePeloNome.DeFabrica();

        /// <summary>
        /// As regras com que o filtro vermelho do Revit foi montado da última vez: se diferem de <see cref="RegrasDeDetalhe"/>
        /// (regras salvas, desfazer, filtro mexido), o filtro é refeito.
        /// </summary>
        public List<string> RegrasNoFiltro { get; set; } = new();

        /// <summary>
        /// Volta as configurações de uma tela às de fábrica. Só as escolhas da tela: conjuntos, marcas de detalhe,
        /// conferências, a folha inicial e os formatos de folha (que dependem do projeto) ficam.
        /// </summary>
        public void RestaurarPadroes(TelaComPadroes tela)
        {
            switch (tela)
            {
                case TelaComPadroes.Numeracao:
                    Prefixos = new();
                    break;
                case TelaComPadroes.Crop:
                    Margens = new();
                    break;
                case TelaComPadroes.Folhas:
                    Folhas = new ConfiguracaoDasFolhas { FolhaInicial = Folhas.FolhaInicial, Formatos = Folhas.Formatos };
                    break;
                case TelaComPadroes.Categorias:
                    Categorias = CategoriasDeParede.DeFabrica();
                    break;
                case TelaComPadroes.Detalhes:
                    RegrasDeDetalhe = RegrasDeDetalhePeloNome.DeFabrica();
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(tela), tela, null);
            }
        }

        /// <summary>O filtro precisa ser remontado: as regras dele não são as de agora.</summary>
        public bool FiltroDesatualizado() =>
            !RegrasNoFiltro.SequenceEqual(RegrasDeDetalhePeloNome.Limpas(RegrasDeDetalhe));

        /// <summary>Marcada pelo usuário com "É detalhe" (não pelo nome).</summary>
        public bool MarcadaComoDetalhe(long elevacao) => Detalhes.Contains(elevacao);

        /// <summary>O nome contém um texto das regras de detalhe.</summary>
        public bool DetalhePeloNome(string? nome) => RegrasDeDetalhePeloNome.Regra(RegrasDeDetalhe, nome) != null;

        /// <summary>De detalhe: marcada pelo usuário ou pelo nome.</summary>
        public bool EhDetalhe(long elevacao, string? nome) => MarcadaComoDetalhe(elevacao) || DetalhePeloNome(nome);

        /// <summary>
        /// Elevações sem vínculo que o usuário já conferiu e disse que não são de detalhe (são de parede). Uma elevação sem
        /// vínculo fora desta lista e dos detalhes é nova: as etapas travam até o usuário conferir. A elevação que sai de um
        /// conjunto já era de parede e entra aqui sozinha.
        /// </summary>
        public List<long> Conferidas { get; set; } = new();

        /// <summary>
        /// Ainda falta o usuário conferir esta elevação sem vínculo (é de detalhe ou de parede?). As de detalhe pelo nome
        /// também passam: o usuário confirma que viu as novas e que não há outros detalhes.
        /// </summary>
        public bool PrecisaConferir(long elevacao) => !MarcadaComoDetalhe(elevacao) && !Conferidas.Contains(elevacao);

        /// <summary>O usuário conferiu estas elevações: as que não marcou como detalhe são de parede. Devolve quantas eram novas.</summary>
        public int Conferir(IEnumerable<long> elevacoes)
        {
            var novas = elevacoes.Distinct().Where(PrecisaConferir).ToList();
            Conferidas.AddRange(novas);
            return novas.Count;
        }

        /// <summary>
        /// O usuário conferiu as novas dizendo que todas são de detalhe: as que já são pelo nome ficam só conferidas (a marca
        /// "É detalhe" nelas sobraria se fossem renomeadas); as outras são marcadas. Devolve quantas mudaram.
        /// </summary>
        public int ConferirComoDetalhe(IEnumerable<(long Id, string Nome)> elevacoes)
        {
            var lista = elevacoes.DistinctBy(elevacao => elevacao.Id).ToList();
            var peloNome = lista.Where(elevacao => DetalhePeloNome(elevacao.Nome)).Select(elevacao => elevacao.Id).ToList();
            return Conferir(peloNome) + MarcarComoDetalhe(lista.Select(elevacao => elevacao.Id).Except(peloNome));
        }

        /// <summary>
        /// Marca (ou desmarca) as elevações como de detalhe. A de um conjunto sai dele (o conjunto fica sem elevação).
        /// Devolve quantas mudaram.
        /// </summary>
        public int MarcarComoDetalhe(IEnumerable<long> elevacoes, bool detalhe = true)
        {
            var mudaram = 0;
            foreach (var elevacao in elevacoes.Distinct())
            {
                if (!detalhe)
                {
                    // Desmarcar é dizer que é de parede: já fica conferida.
                    if (Detalhes.Remove(elevacao))
                    {
                        Conferir(new[] { elevacao });
                        mudaram++;
                    }
                }
                else if (!MarcadaComoDetalhe(elevacao))
                {
                    if (ConjuntoDaElevacao(elevacao) is { } conjunto)
                        conjunto.Elevacao = null;
                    Detalhes.Add(elevacao);
                    Conferidas.Remove(elevacao);
                    mudaram++;
                }
            }
            return mudaram;
        }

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

        /// <summary>Desfaz o conjunto; a elevação dele (se tinha) fica sem vínculo, já conferida como de parede.</summary>
        public void Remover(ConjuntoDeElevacao conjunto)
        {
            Conjuntos.Remove(conjunto);
            if (conjunto.Elevacao is { } elevacao)
                Conferir(new[] { elevacao });
        }

        /// <summary>A elevação foi apagada: sai do conjunto (desfeito), da marca de detalhe e da conferência.</summary>
        public void EsquecerElevacao(long elevacao)
        {
            if (ConjuntoDaElevacao(elevacao) is { } conjunto)
                Conjuntos.Remove(conjunto);
            Detalhes.Remove(elevacao);
            Conferidas.Remove(elevacao);
        }

        /// <summary>Solta a elevação de qualquer conjunto (e da marca de detalhe: ela vai ser de parede).</summary>
        private void Desvincular(long elevacao)
        {
            Detalhes.Remove(elevacao);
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
                    Remover(conjunto);
                    continue;
                }

                if (conjunto.ParedeDeReferencia == parede)
                    conjunto.ParedeDeReferencia = conjunto.Paredes[0];
            }
        }
    }
}
