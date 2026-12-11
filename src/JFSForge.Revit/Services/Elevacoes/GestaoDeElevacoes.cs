using Autodesk.Revit.DB;
using JFSForge.Core.Elevacoes;

namespace JFSForge.Revit.Services.Elevacoes
{
    /// <summary>Um tipo de parede na lista do Gerenciador: quantas paredes, quantas já com elevação, e o prefixo dele.</summary>
    internal sealed record TipoNaLista(string Tipo, string Prefixo, int Paredes, int ComElevacao, string Categoria);

    /// <summary>Quantas paredes cada categoria acha (por Id) e quantas não têm categoria nenhuma.</summary>
    internal sealed record ContagemPorCategoria(Dictionary<string, int> PorCategoria, int SemCategoria);

    /// <summary>
    /// Elevação de parede sem vínculo e a parede que ela parece mostrar. Vinculável: a parede ainda não tem elevação
    /// (o Vincular a liga; uma só por parede).
    /// </summary>
    internal sealed record ElevacaoSemVinculoInferida(ViewSection Vista, Wall? Parede, bool Vinculavel);

    /// <summary>O que a limpeza fez.</summary>
    internal sealed record ResultadoDaLimpezaDeElevacoes(int MarcadoresApagados, int VinculosSoltos, int ParedesRetiradas, int ConjuntosDesfeitos);

    /// <summary>
    /// Operações do Gerenciador sobre o projeto inteiro: as paredes que entram (as de categorias incluídas, pelo comentário
    /// de tipo), criar todas as elevações que faltam, limpar marcadores vazios e vínculos quebrados, e renumerar.
    /// </summary>
    internal static class GestaoDeElevacoes
    {
        // ===== Paredes e tipos =====

        /// <summary>O comentário de tipo da parede (Comentários de tipo do WallType), que diz a categoria dela.</summary>
        public static string? ComentarioDoTipo(Wall parede) =>
            parede.WallType.get_Parameter(BuiltInParameter.ALL_MODEL_TYPE_COMMENTS)?.AsString();

        /// <summary>A parede entra no Gerenciador: a categoria do comentário de tipo dela está incluída.</summary>
        public static bool Incluida(DadosDasElevacoes dados, Wall parede) => dados.Inclui(ComentarioDoTipo(parede));

        /// <summary>Paredes que podem ter elevação: retas ou curvas com eixo, não cortina, não membro de empilhada.</summary>
        private static IEnumerable<Wall> Candidatas(Document doc) =>
            new FilteredElementCollector(doc)
                .OfClass(typeof(Wall))
                .Cast<Wall>()
                .Where(parede => parede.Location is LocationCurve { Curve.Length: > 1e-6 })
                .Where(parede => parede.WallType.Kind != WallKind.Curtain && !parede.IsStackedWallMember);

        /// <summary>Paredes que o Gerenciador considera: as candidatas de categorias incluídas.</summary>
        public static List<Wall> Paredes(Document doc, DadosDasElevacoes dados) =>
            Candidatas(doc).Where(parede => Incluida(dados, parede)).ToList();

        /// <summary>Todas as paredes candidatas por categoria (incluída ou não) e as sem categoria.</summary>
        public static ContagemPorCategoria ContarPorCategoria(Document doc, DadosDasElevacoes dados)
        {
            var porCategoria = dados.Categorias.ToDictionary(categoria => categoria.Id, _ => 0);
            var semCategoria = 0;
            foreach (var parede in Candidatas(doc))
            {
                if (dados.CategoriaDoComentario(ComentarioDoTipo(parede)) is { } categoria)
                    porCategoria[categoria.Id]++;
                else
                    semCategoria++;
            }
            return new ContagemPorCategoria(porCategoria, semCategoria);
        }

        /// <summary>A parede está representada por uma elevação que existe (como referência ou conexão).</summary>
        public static bool TemElevacao(Document doc, DadosDasElevacoes dados, Wall parede) =>
            dados.ConjuntoDaParede(parede.Id.Value) is { } conjunto && ServicoDeElevacoes.Vista(doc, conjunto) != null;

        /// <summary>Os tipos das paredes consideradas, na ordem das categorias e depois do nome.</summary>
        public static List<TipoNaLista> Tipos(Document doc, DadosDasElevacoes dados) =>
            Paredes(doc, dados)
                .GroupBy(parede => parede.WallType.Name)
                .Select(grupo => (Grupo: grupo, Categoria: dados.CategoriaDoComentario(ComentarioDoTipo(grupo.First()))!))
                .OrderBy(item => dados.Categorias.IndexOf(item.Categoria))
                .ThenBy(item => item.Grupo.Key, StringComparer.CurrentCultureIgnoreCase)
                .Select(item => new TipoNaLista(
                    item.Grupo.Key,
                    dados.PrefixoDoTipo(item.Grupo.Key),
                    item.Grupo.Count(),
                    item.Grupo.Count(parede => TemElevacao(doc, dados, parede)),
                    item.Categoria.Nome))
                .ToList();

        /// <summary>Paredes das categorias incluídas que não estão em nenhum conjunto (feitas depois ou à mão).</summary>
        public static List<Wall> ParedesSemConjunto(Document doc, DadosDasElevacoes dados) =>
            Paredes(doc, dados).Where(parede => dados.ConjuntoDaParede(parede.Id.Value) == null).ToList();

        /// <summary>Quantas elevações o "Criar todas" faria: paredes fora de qualquer conjunto + conjuntos sem elevação.</summary>
        public static int ElevacoesQueFaltam(Document doc, DadosDasElevacoes dados)
        {
            var paredes = Paredes(doc, dados);
            return paredes.Count(parede => dados.ConjuntoDaParede(parede.Id.Value) == null)
                + ConjuntosSemElevacao(doc, dados, paredes).Count();
        }

        /// <summary>Conjuntos sem elevação cuja referência entra na lista (existe e não é vedação fora da opção).</summary>
        private static IEnumerable<ConjuntoDeElevacao> ConjuntosSemElevacao(Document doc, DadosDasElevacoes dados, List<Wall> paredes)
        {
            var consideradas = paredes.Select(parede => parede.Id.Value).ToHashSet();
            return dados.Conjuntos.Where(conjunto =>
                consideradas.Contains(conjunto.ParedeDeReferencia) && ServicoDeElevacoes.Vista(doc, conjunto) == null);
        }

        /// <summary>
        /// Por que Criar todas e Renumerar ainda não podem rodar (o passo anterior que falta, ver
        /// <see cref="EtapasDasElevacoes"/>); null = pode.
        /// </summary>
        public static (string? Vincular, string? CriarTodas, string? Renumerar) Bloqueios(
            Document doc, DadosDasElevacoes dados, List<ElevacaoSemVinculoInferida>? semVinculo = null)
        {
            var pendencias = Pendencias(doc, dados, semVinculo ?? SemVinculo(doc, dados));
            return (EtapasDasElevacoes.BloqueioDeVincular(pendencias),
                EtapasDasElevacoes.BloqueioDeCriarTodas(pendencias),
                EtapasDasElevacoes.BloqueioDeRenumerar(pendencias));
        }

        /// <summary>
        /// O que falta resolver. Não conferidas: as sem vínculo e as de detalhe (pelo nome) que o usuário ainda não viu.
        /// Detalhes fora das regras: só marcadas com "É detalhe", com o nome sem texto das regras.
        /// </summary>
        public static PendenciasDasElevacoes Pendencias(Document doc, DadosDasElevacoes dados, List<ElevacaoSemVinculoInferida> semVinculo)
        {
            var detalhes = ServicoDeElevacoes.ElevacoesDeDetalhe(doc, dados);
            var naoConferidas = semVinculo.Select(item => item.Vista).Concat(detalhes.Select(item => item.Vista))
                .Count(vista => dados.PrecisaConferir(vista.Id.Value));
            return new(VinculosQuebrados(doc, dados), semVinculo.Count(item => item.Vinculavel), semVinculo.Count, ElevacoesQueFaltam(doc, dados),
                naoConferidas, detalhes.Count(item => item.Regra == null));
        }

        /// <summary>
        /// As elevações de parede sem vínculo, cada uma com a parede que parece mostrar. Vinculável só a primeira de cada
        /// parede que ainda não tem elevação: as outras seriam duplicadas (vincular outra parede ou apagar).
        /// </summary>
        public static List<ElevacaoSemVinculoInferida> SemVinculo(Document doc, DadosDasElevacoes dados)
        {
            var paredesJaUsadas = new HashSet<long>();
            return ServicoDeElevacoes.ElevacoesSemVinculo(doc, dados).Select(vista =>
            {
                var parede = ServicoDeElevacoes.ParedeInferida(doc, dados, vista);
                var vinculavel = parede != null
                    && (dados.ConjuntoDaParede(parede.Id.Value) is not { } conjunto || ServicoDeElevacoes.Vista(doc, conjunto) == null)
                    && paredesJaUsadas.Add(parede.Id.Value);
                return new ElevacaoSemVinculoInferida(vista, parede, vinculavel);
            }).ToList();
        }

        // ===== Criar todas =====

        /// <summary>
        /// Cria todas as elevações que faltam (transação aberta): uma por parede que não está em nenhum conjunto, e a de
        /// cada conjunto sem elevação. Conexões não ganham elevação (já aparecem na do conjunto). O marcador vai na planta
        /// do pavimento da parede (a ativa, se for desse pavimento).
        /// </summary>
        public static (List<string> Criadas, List<string> Puladas) CriarTodas(Document doc, DadosDasElevacoes dados, View? vistaAtiva)
        {
            var tipo = CriadorDeElevacao.TipoDeElevacao(doc) ?? throw new InvalidOperationException("O projeto não tem um tipo de vista de elevação.");
            var plantas = new Dictionary<ElementId, ViewPlan?>();
            var criadas = new List<string>();
            var puladas = new List<string>();

            var paredes = Paredes(doc, dados);
            var paraCriar = ConjuntosSemElevacao(doc, dados, paredes).ToList();
            paraCriar.AddRange(paredes
                .Where(parede => dados.ConjuntoDaParede(parede.Id.Value) == null)
                .Select(parede => dados.Criar(parede.Id.Value, Array.Empty<long>()))
                .ToList());

            foreach (var conjunto in paraCriar)
            {
                conjunto.Paredes.RemoveAll(id => doc.GetElement(new ElementId(id)) is not Wall);
                var referencia = (Wall)doc.GetElement(new ElementId(conjunto.ParedeDeReferencia));
                if (!plantas.TryGetValue(referencia.LevelId, out var planta))
                    plantas[referencia.LevelId] = planta = PlantaDoNivel(doc, referencia.LevelId, vistaAtiva);

                if (planta == null)
                {
                    puladas.Add($"Parede {referencia.Id.Value}: nenhuma planta do pavimento dela para pôr o marcador");
                    continue;
                }

                criadas.Add(ServicoDeElevacoes.CriarElevacao(doc, dados, conjunto, tipo, planta).Name);
            }

            return (criadas, puladas);
        }

        /// <summary>Planta onde o marcador de uma parede do nível aparece: a ativa se for desse nível, senão a primeira de piso dele.</summary>
        public static ViewPlan? PlantaDoNivel(Document doc, ElementId nivel, View? vistaAtiva)
        {
            if (vistaAtiva is ViewPlan ativa && ativa.GenLevel?.Id == nivel)
                return ativa;

            return new FilteredElementCollector(doc)
                .OfClass(typeof(ViewPlan))
                .Cast<ViewPlan>()
                .Where(planta => !planta.IsTemplate && planta.GenLevel?.Id == nivel)
                .OrderBy(planta => planta.ViewType == ViewType.FloorPlan ? 0 : planta.ViewType == ViewType.EngineeringPlan ? 1 : 2)
                .ThenBy(planta => planta.Name, StringComparer.CurrentCultureIgnoreCase)
                .FirstOrDefault(planta => planta.ViewType is ViewType.FloorPlan or ViewType.EngineeringPlan or ViewType.CeilingPlan);
        }

        // ===== Limpar =====

        public static List<ElevationMarker> MarcadoresVazios(Document doc) =>
            new FilteredElementCollector(doc)
                .OfClass(typeof(ElevationMarker))
                .Cast<ElevationMarker>()
                .Where(marcador => !marcador.HasElevations())
                .ToList();

        /// <summary>Quantos vínculos estão quebrados (elevação ou parede excluída).</summary>
        public static int VinculosQuebrados(Document doc, DadosDasElevacoes dados) =>
            dados.Conjuntos.Count(conjunto => ServicoDeElevacoes.Situacao(doc, conjunto)
                is SituacaoDoConjunto.ElevacaoExcluida or SituacaoDoConjunto.ParedeExcluida or SituacaoDoConjunto.ReferenciaExcluida);

        /// <summary>
        /// Apaga os marcadores de elevação vazios (o antigo Limpar Elevações) e arruma os vínculos quebrados: solta a
        /// elevação excluída, tira as paredes excluídas e desfaz o conjunto que perdeu a referência (transação aberta).
        /// </summary>
        public static ResultadoDaLimpezaDeElevacoes Limpar(Document doc, DadosDasElevacoes dados)
        {
            var vazios = MarcadoresVazios(doc).Select(marcador => marcador.Id).ToList();
            if (vazios.Count > 0)
                doc.Delete(vazios);

            int soltos = 0, retiradas = 0, desfeitos = 0;
            foreach (var conjunto in dados.Conjuntos.ToList())
            {
                if (doc.GetElement(new ElementId(conjunto.ParedeDeReferencia)) is not Wall)
                {
                    dados.Remover(conjunto);
                    desfeitos++;
                    continue;
                }

                retiradas += conjunto.Paredes.RemoveAll(id => doc.GetElement(new ElementId(id)) is not Wall);
                if (conjunto.Elevacao != null && ServicoDeElevacoes.Vista(doc, conjunto) == null)
                {
                    conjunto.Elevacao = null;
                    soltos++;
                }
            }

            return new ResultadoDaLimpezaDeElevacoes(vazios.Count, soltos, retiradas, desfeitos);
        }

        // ===== Renumerar =====

        /// <summary>Elevações que a renumeração alcança, com o prefixo de cada uma (pelo tipo da parede de referência).</summary>
        public static List<(ViewSection Vista, string Prefixo, string Tipo)> ElevacoesNumeradas(Document doc, DadosDasElevacoes dados) =>
            dados.Conjuntos
                .Select(conjunto => (Vista: ServicoDeElevacoes.Vista(doc, conjunto), Referencia: doc.GetElement(new ElementId(conjunto.ParedeDeReferencia)) as Wall))
                .Where(item => item.Vista != null && item.Referencia != null)
                .Where(item => Incluida(dados, item.Referencia!))
                .Select(item => (item.Vista!, dados.PrefixoDoTipo(item.Referencia!.WallType.Name), item.Referencia!.WallType.Name))
                .ToList();

        /// <summary>
        /// Renumera todas as elevações dos conjuntos — vistas ou não na vista ativa — pela regra do Renumerador, cada
        /// prefixo contando do 1 (transação aberta). Só depois do Vincular: elevação sem vínculo fica de fora (o bloqueio
        /// das etapas impede chegar aqui com alguma). Se algum nome final já é de outra vista, nada muda e o nome vem no problema.
        /// </summary>
        public static (Dictionary<string, int> PorPrefixo, string? Problema) Renumerar(Document doc, DadosDasElevacoes dados) =>
            Nomear(doc, ElevacoesNumeradas(doc, dados).Select(item => (item.Vista, item.Prefixo)).ToList());

        /// <summary>
        /// Renumerador legado, para projetos em andamento: todas as elevações do projeto (menos as de detalhe), sem
        /// conjuntos nem etapas. O prefixo vem do nome do tipo da parede que a elevação mostra (a do conjunto, se tiver;
        /// senão a inferida, de qualquer categoria); sem parede achada, a elevação fica como está e vai em SemParede.
        /// Nada é gravado no projeto além dos nomes (transação aberta): não destrava o Organizar das folhas.
        /// </summary>
        public static (Dictionary<string, int> PorPrefixo, List<string> SemParede, string? Problema) RenumerarLegado(Document doc, DadosDasElevacoes dados)
        {
            var elevacoes = new List<(ViewSection Vista, string Prefixo)>();
            var semParede = new List<string>();
            foreach (var vista in new FilteredElementCollector(doc).OfClass(typeof(ViewSection)).Cast<ViewSection>()
                         .Where(vista => !vista.IsTemplate && vista.ViewType == ViewType.Elevation && !dados.EhDetalhe(vista.Id.Value, vista.Name)))
            {
                var parede = dados.ConjuntoDaElevacao(vista.Id.Value) is { } conjunto
                    ? doc.GetElement(new ElementId(conjunto.ParedeDeReferencia)) as Wall
                    : null;
                parede ??= ServicoDeElevacoes.ParedeInferida(doc, dados, vista, qualquerCategoria: true);
                if (parede == null)
                    semParede.Add(vista.Name);
                else
                    elevacoes.Add((vista, dados.PrefixoDoTipo(parede.WallType.Name)));
            }
            var (porPrefixo, problema) = Nomear(doc, elevacoes);
            return (porPrefixo, semParede, problema);
        }

        /// <summary>
        /// Dá os nomes pela regra do Renumerador (cada prefixo do 1; horizontais de cima para baixo, depois verticais).
        /// Se algum nome final já é de outra vista, nada muda e o nome vem no problema.
        /// </summary>
        private static (Dictionary<string, int> PorPrefixo, string? Problema) Nomear(Document doc, List<(ViewSection Vista, string Prefixo)> elevacoes)
        {
            var nomes = RenumeracaoDeElevacoes.Numerar(elevacoes.Select(item =>
            {
                var origem = item.Vista.Origin;
                var direcao = item.Vista.ViewDirection;
                return new ElevacaoARenumerar(item.Vista.Id.Value, item.Prefixo, origem.X, origem.Y, origem.Z,
                    Horizontal: Math.Abs(direcao.Y) > Math.Abs(direcao.X));
            }));

            var daRenumeracao = nomes.Select(item => item.Id).ToHashSet();
            var nomesDeFora = new FilteredElementCollector(doc)
                .OfClass(typeof(View)).Cast<View>()
                .Where(vista => !daRenumeracao.Contains(vista.Id.Value))
                .Select(vista => vista.Name)
                .ToHashSet();
            var emUso = nomes.FirstOrDefault(item => nomesDeFora.Contains(item.Nome));
            if (emUso.Nome != null)
                return (new(), $"O nome \"{emUso.Nome}\" já é de outra vista fora da renumeração. Troque o prefixo do tipo ou renomeie essa vista.");

            // Nomes temporários primeiro: liberam os finais mesmo que as elevações já usem algum deles.
            var marca = Guid.NewGuid().ToString("N").Substring(0, 8);
            var vistas = nomes.Select(item => (Vista: (View)doc.GetElement(new ElementId(item.Id)), item.Nome)).ToList();
            for (var indice = 0; indice < vistas.Count; indice++)
                vistas[indice].Vista.Name = $"__JFS_TMP_{marca}_{indice}";
            foreach (var (vista, nome) in vistas)
                vista.Name = nome;

            var porPrefixo = elevacoes.GroupBy(item => item.Prefixo).ToDictionary(grupo => grupo.Key, grupo => grupo.Count());
            return (porPrefixo, null);
        }
    }
}
