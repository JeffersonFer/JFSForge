using Autodesk.Revit.DB;
using JFSForge.Core.Elevacoes;

namespace JFSForge.Revit.Services.Elevacoes
{
    /// <summary>Uma folha que tem elevação de conjunto: as elevações dela e as outras vistas/tabelas que estão nela.</summary>
    internal sealed record FolhaDetectada(ViewSheet Folha, List<ViewSection> Elevacoes, List<string> Outras);

    /// <summary>Um formato incluído pelo usuário: o tipo de carimbo (null se foi apagado do projeto) e o tamanho medido.</summary>
    internal sealed record FormatoIncluido(FormatoDeFolha Formato, FamilySymbol? Tipo);

    /// <summary>
    /// Como as folhas de elevações estão agora, lido do modelo (guardados só a folha inicial, os formatos e as medidas: o
    /// Revit já sabe em que folha está cada vista). Gerenciadas: a inicial e as folhas com elevação depois dela (na
    /// ordem dos números). Carimbos: os tipos de carimbo do projeto, para incluir formatos. Titulos: os tipos de vista na
    /// folha (o que define o título). Bloqueio: por que ainda não
    /// dá para organizar; null = dá.
    /// </summary>
    internal sealed record SituacaoDasFolhas(
        ViewSheet? Inicial, List<ViewSheet> Todas, List<FolhaDetectada> Detectadas, List<ViewSection> Elevacoes,
        List<ViewSection> ForaDeFolha, List<FormatoIncluido> Formatos, List<FamilySymbol> Carimbos, List<ElementType> Titulos, string? Bloqueio)
    {
        public List<ViewSheet> Gerenciadas =>
            Inicial == null
                ? new List<ViewSheet>()
                : Detectadas.Select(detectada => detectada.Folha)
                    .Where(folha => OrdemNatural.Comparar(folha.SheetNumber, Inicial.SheetNumber) > 0)
                    .Prepend(Inicial)
                    .ToList();
    }

    /// <summary>O que organizar faz (ou fez): cada folha (com o formato) e as elevações dela, as folhas apagadas e os avisos.</summary>
    internal sealed record PlanoDasFolhas(List<(string Folha, string Formato, bool Nova, List<string> Elevacoes)> Folhas, List<string> Apagadas, List<string> Avisos);

    /// <summary>
    /// Folhas de elevações: detectar como estão e organizar (refazer tudo). Organizar tira as elevações de conjunto das
    /// folhas gerenciadas, mede a crop de cada uma colocada na folha inicial (o título é posicionado, mas não conta no espaço) e cada formato incluído, e distribui
    /// pelas regras de <see cref="MontagemDeFolhas"/>: reaproveita as folhas na ordem (trocando o carimbo para o formato
    /// da vez), cria as que faltam (nome da inicial, próximo número livre) e apaga as que sobram vazias. Detalhes nunca
    /// entram (não são elevação de conjunto).
    /// </summary>
    internal static class FolhasDeElevacoes
    {
        public const string NomeDaTransacao = "Elevações · organizar folhas";

        public static SituacaoDasFolhas Situacao(Document doc, DadosDasElevacoes dados, string? bloqueioDasEtapas)
        {
            var elevacoes = GestaoDeElevacoes.ElevacoesNumeradas(doc, dados)
                .Select(item => item.Vista)
                .OrderBy(vista => vista.Name, OrdemNatural.Comparador)
                .ToList();
            var daElevacao = elevacoes.ToDictionary(vista => vista.Id);

            var todas = new FilteredElementCollector(doc).OfClass(typeof(ViewSheet)).Cast<ViewSheet>()
                .Where(folha => !folha.IsPlaceholder)
                .OrderBy(folha => folha.SheetNumber, OrdemNatural.Comparador)
                .ToList();
            var detectadas = new List<FolhaDetectada>();
            var emFolha = new HashSet<ElementId>();
            foreach (var folha in todas)
            {
                var vistas = folha.GetAllPlacedViews().Select(id => doc.GetElement(id)).OfType<View>().ToList();
                var dela = vistas.Where(vista => daElevacao.ContainsKey(vista.Id)).Cast<ViewSection>().ToList();
                if (dela.Count == 0)
                    continue;
                emFolha.UnionWith(dela.Select(vista => vista.Id));
                var outras = vistas.Where(vista => !daElevacao.ContainsKey(vista.Id)).Select(vista => vista.Name)
                    .Concat(Tabelas(doc, folha).Select(tabela => tabela.Name))
                    .ToList();
                detectadas.Add(new FolhaDetectada(folha, dela, outras));
            }

            var inicial = dados.Folhas.FolhaInicial is { } id && doc.GetElement(new ElementId(id)) is ViewSheet escolhida && !escolhida.IsPlaceholder
                ? escolhida
                : null;
            var formatos = dados.Folhas.Formatos
                .Select(formato => new FormatoIncluido(formato, doc.GetElement(new ElementId(formato.Id)) as FamilySymbol))
                .ToList();
            var carimbos = new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_TitleBlocks).WhereElementIsElementType()
                .Cast<FamilySymbol>()
                .OrderBy(NomeDoFormato, OrdemNatural.Comparador)
                .ToList();
            var foraDeFolha = elevacoes.Where(vista => !emFolha.Contains(vista.Id)).ToList();
            var situacao = new SituacaoDasFolhas(inicial, todas, detectadas, elevacoes, foraDeFolha, formatos, carimbos, VistasNaFolha.Tipos(doc), null);
            return situacao with { Bloqueio = Bloqueio(situacao, dados.Folhas, bloqueioDasEtapas) };
        }

        public static string NomeDoFormato(FamilySymbol tipo) => $"{tipo.FamilyName}: {tipo.Name}";

        private static string? Bloqueio(SituacaoDasFolhas situacao, ConfiguracaoDasFolhas configuracao, string? bloqueioDasEtapas)
        {
            if (situacao.Inicial is not { } inicial)
                return "Escolha a folha inicial: crie no Revit a primeira folha de elevações (com o número) e escolha ela aqui.";
            if (situacao.Formatos.Count == 0)
                return "Inclua ao menos um formato de folha (o carimbo que as folhas de elevações podem usar).";
            if (situacao.Formatos.FirstOrDefault(formato => formato.Tipo == null) is { } apagado)
                return $"Um formato incluído (tipo {apagado.Formato.Id}) não existe mais no projeto: exclua ele da lista.";
            if (situacao.Formatos.FirstOrDefault(formato => configuracao.AreaUtil(formato.Formato) is var area && (area.Largura <= 1 || area.Altura <= 1)) is { } semArea)
                return $"As margens não deixam área útil em {NomeDoFormato(semArea.Tipo!)}: diminua as margens.";
            if (bloqueioDasEtapas != null)
                return bloqueioDasEtapas;
            if (situacao.Elevacoes.Count == 0)
                return "Nenhuma elevação de conjunto para pôr nas folhas.";

            var antes = situacao.Detectadas.Where(detectada => OrdemNatural.Comparar(detectada.Folha.SheetNumber, inicial.SheetNumber) < 0).ToList();
            if (antes.Count > 0)
                return $"{string.Join(", ", antes.Select(detectada => Rotulo(detectada.Folha)))} têm elevações e vêm antes da folha inicial: escolha a primeira delas como inicial ou tire as elevações dela.";

            var comOutras = situacao.Detectadas.Where(detectada => detectada.Outras.Count > 0).ToList();
            if (comOutras.Count > 0)
                return "Tire das folhas de elevações o que não é elevação de conjunto (o Organizar refaz essas folhas): "
                    + string.Join("; ", comOutras.Select(detectada => $"{Rotulo(detectada.Folha)}: {string.Join(", ", detectada.Outras)}")) + ".";
            return null;
        }

        /// <summary>
        /// O tamanho (cm) do carimbo deste tipo, numa folha provisória criada e apagada aqui (transação aberta); null se o
        /// carimbo não tem tamanho.
        /// </summary>
        public static (double LarguraCm, double AlturaCm)? MedirFormato(Document doc, FamilySymbol tipo)
        {
            var provisoria = ViewSheet.Create(doc, tipo.Id);
            doc.Regenerate();
            var caixa = Carimbo(doc, provisoria)?.get_BoundingBox(provisoria);
            doc.Delete(provisoria.Id);
            return caixa == null ? null : (Unidades.EmCm(caixa.Max.X - caixa.Min.X), Unidades.EmCm(caixa.Max.Y - caixa.Min.Y));
        }

        /// <summary>
        /// Organiza (refaz) as folhas. Com <paramref name="aplicar"/> falso, faz tudo e desfaz no fim: é a prévia (as medidas
        /// das vistas só saem com elas na folha). Quem chama confere antes o <see cref="SituacaoDasFolhas.Bloqueio"/>.
        /// </summary>
        public static PlanoDasFolhas Organizar(Document doc, DadosDasElevacoes dados, SituacaoDasFolhas situacao, bool aplicar)
        {
            var inicial = situacao.Inicial!;
            var configuracao = dados.Folhas;
            var gerenciadas = situacao.Gerenciadas;
            var idsDasElevacoes = situacao.Elevacoes.Select(vista => vista.Id).ToHashSet();
            var avisos = new List<string>();

            using var transacao = new Transaction(doc, NomeDaTransacao);
            var opcoes = transacao.GetFailureHandlingOptions();
            opcoes.SetFailuresPreprocessor(new SemAvisos());
            transacao.SetFailureHandlingOptions(opcoes);
            transacao.Start();

            // 1. Mede os formatos de novo (o carimbo pode ter mudado desde que foi incluído).
            var tipos = situacao.Formatos.ToDictionary(formato => formato.Formato.Id, formato => formato.Tipo!);
            var formatos = MedirFormatos(doc, tipos, avisos);
            if (formatos.Count == 0)
            {
                transacao.RollBack();
                return new PlanoDasFolhas(new(), new(), avisos.Append("Nenhum formato com tamanho: nada foi organizado.").ToList());
            }

            // 2. Tira as elevações das folhas gerenciadas (sem tipo de título escolhido, o delas vira o das novas).
            var antigas = gerenciadas.SelectMany(folha => folha.GetAllViewports()).Select(id => doc.GetElement(id)).OfType<Viewport>()
                .Where(vista => idsDasElevacoes.Contains(vista.ViewId))
                .ToList();
            var tipoDaVista = TipoDaVista(situacao, configuracao, antigas, avisos);
            doc.Delete(antigas.Select(vista => vista.Id).ToList());

            // 3. Põe todas na inicial, posiciona o título pela crop e mede a crop.
            var colocadas = new Dictionary<long, Viewport>();
            foreach (var vista in situacao.Elevacoes)
            {
                if (!Viewport.CanAddViewToSheet(doc, inicial.Id, vista.Id))
                {
                    avisos.Add($"{vista.Name}: já está numa folha fora das de elevações (fica onde está).");
                    continue;
                }
                colocadas[vista.Id.Value] = VistasNaFolha.Colocar(doc, inicial, vista.Id, tipoDaVista);
            }
            doc.Regenerate();
            VistasNaFolha.PosicionarTitulos(doc, colocadas.Values, configuracao);
            var medidas = colocadas.ToDictionary(item => item.Key, item => VistasNaFolha.Medir(item.Value));

            // 4. Distribui; cada folha recebe o carimbo do formato dela (as que faltam são criadas).
            var montagem = MontagemDeFolhas.Montar(
                situacao.Elevacoes.Where(vista => medidas.ContainsKey(vista.Id.Value))
                    .Select(vista => medidas[vista.Id.Value].ParaMontar(vista.Id.Value))
                    .ToList(),
                formatos, configuracao);

            var (folhas, novas) = PrepararFolhas(doc, situacao, montagem, tipos);
            doc.Regenerate();

            var nomes = situacao.Elevacoes.ToDictionary(vista => vista.Id.Value, vista => vista.Name);
            var plano = new List<(string, string, bool, List<string>)>();
            for (var i = 0; i < montagem.Folhas.Count; i++)
            {
                var folha = folhas[i];
                var caixa = Carimbo(doc, folha)!.get_BoundingBox(folha);
                var cantoSuperiorEsquerdo = new XYZ(caixa.Min.X + Unidades.Cm(configuracao.MargemEsquerdaCm), caixa.Max.Y - Unidades.Cm(configuracao.MargemSuperiorCm), 0);
                foreach (var posicao in montagem.Folhas[i].Vistas)
                {
                    var vista = colocadas[posicao.Id];
                    if (folha.Id != inicial.Id)
                        vista = VistasNaFolha.Mover(doc, vista, folha, tipoDaVista);
                    var medida = medidas[posicao.Id];
                    var cantoInferiorEsquerdo = new XYZ(
                        cantoSuperiorEsquerdo.X + Unidades.Cm(posicao.Esquerda),
                        cantoSuperiorEsquerdo.Y - Unidades.Cm(posicao.Topo) - medida.Altura, 0);
                    vista.SetBoxCenter(cantoInferiorEsquerdo + medida.DoCantoAoCentro);
                }
                plano.Add((Rotulo(folha), NomeDoFormato(tipos[montagem.Folhas[i].Formato]), novas.Contains(folha.Id),
                    montagem.Folhas[i].Vistas.Select(posicao => nomes[posicao.Id]).ToList()));
            }
            avisos.AddRange(montagem.MaioresQueAArea.Select(id => $"{nomes[id]}: maior que a área útil do maior formato, ficou sozinha numa folha (passa do limite)."));
            if (montagem.QuantitativoSemEspaco)
                avisos.Add("A última folha não conseguiu deixar livre a faixa do quantitativo: as vistas dela não cabem com a faixa.");

            // 5. Apaga as que sobraram vazias.
            var apagadas = new List<string>();
            foreach (var sobra in folhas.Skip(montagem.Folhas.Count))
            {
                if (sobra.GetAllPlacedViews().Count == 0 && !Tabelas(doc, sobra).Any())
                {
                    apagadas.Add(Rotulo(sobra));
                    doc.Delete(sobra.Id);
                }
                else
                {
                    avisos.Add($"{Rotulo(sobra)} ficou sem elevações, mas tem outras vistas: não foi apagada.");
                }
            }

            if (aplicar)
                transacao.Commit();
            else
                transacao.RollBack();
            return new PlanoDasFolhas(plano, apagadas, avisos);
        }

        /// <summary>Os formatos com o tamanho de agora; o que não tem tamanho fica de fora, com aviso.</summary>
        private static List<FormatoDeFolha> MedirFormatos(Document doc, Dictionary<long, FamilySymbol> tipos, List<string> avisos)
        {
            var formatos = new List<FormatoDeFolha>();
            foreach (var (idDoTipo, tipo) in tipos)
            {
                if (MedirFormato(doc, tipo) is { } medida)
                    formatos.Add(new FormatoDeFolha { Id = idDoTipo, LarguraCm = medida.LarguraCm, AlturaCm = medida.AlturaCm });
                else
                    avisos.Add($"{NomeDoFormato(tipo)}: o carimbo não tem tamanho, ficou de fora.");
            }
            return formatos;
        }

        /// <summary>O tipo de vista na folha das elevações: o escolhido na configuração ou, sem ele, o das que já estavam nas folhas.</summary>
        private static ElementId? TipoDaVista(SituacaoDasFolhas situacao, ConfiguracaoDasFolhas configuracao, List<Viewport> antigas, List<string> avisos)
        {
            var dasAntigas = antigas.FirstOrDefault()?.GetTypeId();
            if (configuracao.TipoDoTitulo is not { } escolhido)
                return dasAntigas;
            if (situacao.Titulos.FirstOrDefault(titulo => titulo.Id.Value == escolhido) is { } titulo)
                return titulo.Id;
            avisos.Add("O tipo de título escolhido não existe mais no projeto: ficou o que as vistas já tinham.");
            return dasAntigas;
        }

        /// <summary>
        /// Uma folha para cada folha montada: reaproveita as gerenciadas na ordem (trocando o carimbo para o formato da
        /// vez) e cria as que faltam (nome da inicial, próximo número livre). Devolve todas as gerenciadas e as novas.
        /// </summary>
        private static (List<ViewSheet> Folhas, HashSet<ElementId> Novas) PrepararFolhas(
            Document doc, SituacaoDasFolhas situacao, Montagem montagem, Dictionary<long, FamilySymbol> tipos)
        {
            var folhas = situacao.Gerenciadas;
            var numeros = situacao.Todas.Select(folha => folha.SheetNumber).ToList();
            var novas = new HashSet<ElementId>();
            for (var i = 0; i < montagem.Folhas.Count; i++)
            {
                var tipo = tipos[montagem.Folhas[i].Formato];
                if (i < folhas.Count)
                {
                    TrocarCarimbo(doc, folhas[i], tipo);
                    continue;
                }
                var nova = ViewSheet.Create(doc, tipo.Id);
                nova.SheetNumber = OrdemNatural.ProximoNumero(folhas[^1].SheetNumber, numeros);
                nova.Name = situacao.Inicial!.Name;
                numeros.Add(nova.SheetNumber);
                folhas.Add(nova);
                novas.Add(nova.Id);
            }
            return (folhas, novas);
        }

        public static string Rotulo(ViewSheet folha) => $"{folha.SheetNumber} - {folha.Name}";

        private static FamilyInstance? Carimbo(Document doc, ViewSheet folha) =>
            new FilteredElementCollector(doc, folha.Id).OfCategory(BuiltInCategory.OST_TitleBlocks).WhereElementIsNotElementType()
                .OfType<FamilyInstance>()
                .FirstOrDefault();

        /// <summary>Deixa a folha com o carimbo deste tipo: troca o tipo do que ela tem ou, sem nenhum, põe um no canto.</summary>
        private static void TrocarCarimbo(Document doc, ViewSheet folha, FamilySymbol tipo)
        {
            if (Carimbo(doc, folha) is { } carimbo)
            {
                if (carimbo.GetTypeId() != tipo.Id)
                    carimbo.ChangeTypeId(tipo.Id);
                return;
            }
            if (!tipo.IsActive)
                tipo.Activate();
            doc.Create.NewFamilyInstance(XYZ.Zero, tipo, folha);
        }

        private static IEnumerable<ScheduleSheetInstance> Tabelas(Document doc, ViewSheet folha) =>
            new FilteredElementCollector(doc, folha.Id).OfClass(typeof(ScheduleSheetInstance)).Cast<ScheduleSheetInstance>()
                .Where(tabela => !tabela.IsTitleblockRevisionSchedule);

        /// <summary>Avisos do Revit (vista fora da folha, etc.) não param a organização.</summary>
        private sealed class SemAvisos : IFailuresPreprocessor
        {
            public FailureProcessingResult PreprocessFailures(FailuresAccessor falhas)
            {
                foreach (var mensagem in falhas.GetFailureMessages().Where(mensagem => mensagem.GetSeverity() == FailureSeverity.Warning))
                    falhas.DeleteWarning(mensagem);
                return FailureProcessingResult.Continue;
            }
        }
    }
}
