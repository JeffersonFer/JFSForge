using Autodesk.Revit.UI;
using System.Reflection;
using System.Windows.Media.Imaging;

namespace JFSForge.Revit.Application;

public class App : IExternalApplication
{
    public Result OnStartup(UIControlledApplication application)
    {
        // Segurança: um portão só. Quais travas rodam é decidido pelos interruptores de build/Seguranca.props.
        if (!Seguranca.PortaoDeSeguranca.AvaliarInicio())
            return Result.Failed;

        try
        {
            CreateRibbonTab(application, "JFS-Alvenaria");
            CreateRibbonTab(application, "JFS-Concreto");

            CreateButton(application, "JFS-Alvenaria", "Geral", "NotasDaVersaoButton",
                "Notas da\nVersão", "JFSForge.Revit.Commands.NotasDaVersaoCommand",
                "Exibe as notas da versão atual do JFS Forge",
                "NotasDaVersao32.png", "NotasDaVersao16.png");

            CreateButton(application, "JFS-Concreto", "Geral", "NotasDaVersaoButton",
                "Notas da\nVersão", "JFSForge.Revit.Commands.NotasDaVersaoCommand",
                "Exibe as notas da versão atual do JFS Forge",
                "NotasDaVersao32.png", "NotasDaVersao16.png");

            CreateButton(application, "JFS-Alvenaria", "Grupos", "AgruparParedesButton",
                "Agrupar\nElementos", "JFSForge.Revit.Commands.AgruparParedesCommand",
                "Agrupa elementos de alvenaria estrutural relacionados a uma parede",
                "AgruparParedes32.png", "AgruparParedes16.png");

            // Agrupador avançado (docs/agrupador.md): liga/desliga, pré-requisitos e grupos.
            CreateButton(application, "JFS-Alvenaria", "Grupos", "AgrupadorAvancadoButton",
                "Agrupador\navançado", "JFSForge.Revit.Commands.AgrupadorAvancadoCommand",
                "Paredes iguais (grupos com uma parede) compartilham o trabalho: edita-se qualquer uma e as outras recebem a cópia. Desligado por padrão",
                "AgrupadorAvancado32.png", "AgrupadorAvancado16.png");

            // Editor de grupos: colmeia aberta até o Sair; OK replica, Cancelar restaura (rodadas).
            var editorDeGrupos = CreateButton(application, "JFS-Alvenaria", "Grupos", "EditarGrupoButton",
                "Edição", "JFSForge.Revit.Commands.EditarGrupoCommand",
                "Editor de grupos: edite qualquer parede de qualquer grupo com qualquer ferramenta; a colmeia registra (duplo clique abre a elevação). OK replica a última editada de cada grupo, Cancelar desfaz, Sair fecha",
                "EditorDeGrupos32.png", "EditorDeGrupos16.png");
            if (editorDeGrupos != null) // só acende com o Agrupador avançado ligado no projeto (o "Ligar" confere os pré-requisitos)
                editorDeGrupos.AvailabilityClassName = typeof(JFSForge.Revit.Services.Agrupador.DisponibilidadeDoEditor).FullName;
            JFSForge.Revit.Services.Agrupador.BotaoDoEditor.Registrar(editorDeGrupos);

            // Todo o trabalho com elevações (criar, vincular, crop, limpar, renumerar) fica no Gerenciador.
            CreateButton(application, "JFS-Alvenaria", "Elevações", "GerenciadorDeElevacoesButton",
                "Gerenciar\nElevações", "JFSForge.Revit.Commands.GerenciadorDeElevacoesCommand",
                "Cria todas as elevações (uma por parede ou por conjunto de paredes alinhadas), vincula, ajusta e oculta o crop, limpa e renumera pelo prefixo de cada tipo de parede. Os vínculos entre paredes e elevações ficam guardados no projeto",
                "GerenciadorDeElevacoes32.png", "GerenciadorDeElevacoes16.png");

            // Atalhos das operações do Gerenciador, sem abrir a janela: só ícone (o nome vira o título do tooltip), três por coluna.
            CreateStackedIconButtons(application, "JFS-Alvenaria", "Elevações",
                ("CriarElevacoesButton", "Criar elevações", "JFSForge.Revit.Commands.CriarElevacoesCommand",
                    "Cria todas as que faltam (uma por parede ou conjunto), com o crop ajustado. Categorias de parede conforme o Gerenciador",
                    "CriarElevacoes32.png", "CriarElevacoes16.png"),
                ("AnexarParedesButton", "Anexar paredes", "JFSForge.Revit.Commands.AnexarParedesCommand",
                    "A primeira parede escolhida é a principal; as alinhadas escolhidas depois são anexadas à elevação dela. Se alguma já tem elevação, pergunta se apaga",
                    "AnexarParedes32.png", "AnexarParedes16.png"),
                ("AjustarCropButton", "Ajustar crop", "JFSForge.Revit.Commands.AjustarCropCommand",
                    "Enquadra os elementos das paredes em todas as elevações do projeto (menos as de detalhe); as sem vínculo são ligadas à parede que mostram",
                    "AjustarCropElevacoes32.png", "AjustarCropElevacoes16.png"));

            CreateStackedIconButtons(application, "JFS-Alvenaria", "Elevações",
                ("AlternarCropButton", "Ligar/desligar crop", "JFSForge.Revit.Commands.AlternarCropCommand",
                    "Liga ou desliga o contorno do crop em todas as elevações: se algum está visível, desliga todos; se nenhum, liga todos",
                    "OcultarCropElevacoes32.png", "OcultarCropElevacoes16.png"),
                ("LimparElevacoesButton", "Limpar elevações", "JFSForge.Revit.Commands.LimparElevacoesCommand",
                    "Apaga marcadores vazios e desfaz vínculos com elevação ou parede excluída",
                    "LimparElevacoes32.png", "LimparElevacoes16.png"),
                ("RenumerarElevacoesButton", "Renumerar elevações", "JFSForge.Revit.Commands.RenumerarElevacoesCommand",
                    "Todas as do projeto, com o prefixo do tipo da parede (PAR, PLAT…) contando do 1",
                    "RenumerarElevacoes32.png", "RenumerarElevacoes16.png"));

            // Painel Blocos, na ordem do trabalho: 1ª+2ª → 1ª → 2ª → completar → limpar → compatibilizar; configurar por último.
            // Ícones: fonte editável em resources\icons\ribbon\svg.
            // 1ª + 2ª juntas, três variações (D21) num botão com lista; o último usado fica em cima. A 2ª é a definitiva defasada.
            // Ordem: parede inicial (mais eficiente) → pela ordem → todas juntas.
            CreateSplitButton(application, "JFS-Alvenaria", "Blocos", "PrimeiraESegundaFiadaSplit", "1ª + 2ª Fiada",
                ("PrimeiraESegundaFiadaPelaParedeInicialButton", "1ª + 2ª pela\nparede inicial", "JFSForge.Revit.Commands.PrimeiraESegundaFiadaPelaParedeInicialCommand",
                    "Lança a 1ª parede por parede a partir da inicial e, em seguida, a 2ª definitiva defasada. Lançamento direto, sem relatório",
                    "PrimeiraFiadaPelaParedeInicial32.png", "PrimeiraFiadaPelaParedeInicial16.png"),
                ("PrimeiraESegundaFiadaPelaOrdemButton", "1ª + 2ª\npela ordem", "JFSForge.Revit.Commands.PrimeiraESegundaFiadaPelaOrdemCommand",
                    "Clica as paredes na ordem; lança a 1ª parede por parede e, em seguida, a 2ª definitiva defasada. Lançamento direto, sem relatório",
                    "PrimeiraFiadaPelaOrdem32.png", "PrimeiraFiadaPelaOrdem16.png"),
                ("PrimeiraESegundaFiadaButton", "1ª + 2ª\nFiada", "JFSForge.Revit.Commands.PrimeiraESegundaFiadaCommand",
                    "Lança a 1ª fiada (todas as paredes juntas, com relatório) e, em seguida, a 2ª definitiva defasada sobre ela",
                    "PrimeiraESegundaFiada32.png", "PrimeiraESegundaFiada16.png"));

            // 1ª + 2ª automático (10/12): no lugar do antigo botão da 1ª fiada sozinha — grupos mais numerosos primeiro,
            // replicação na hora, sem editor de grupos.
            CreateButton(application, "JFS-Alvenaria", "Blocos", "PrimeiraESegundaFiadaAutomaticoButton",
                "1ª + 2ª\nautomático", "JFSForge.Revit.Commands.PrimeiraESegundaFiadaAutomaticoCommand",
                "Lança a 1ª e a 2ª fiada das paredes selecionadas sem parede inicial: os grupos com mais paredes vão primeiro e são replicados na hora; cada parede segue os blocos que já encontra em volta dela e das cópias do grupo. Um Ctrl+Z desfaz",
                "PrimeiraESegundaFiada32.png", "PrimeiraESegundaFiada16.png");

            CreateButton(application, "JFS-Alvenaria", "Blocos", "SegundaFiadaButton",
                "2ª Fiada", "JFSForge.Revit.Commands.SegundaFiadaCommand",
                "Recria a 2ª fiada das paredes selecionadas a partir da 1ª que está no modelo (a 2ª antiga é substituída); útil depois de editar a 1ª à mão",
                "SegundaFiada32.png", "SegundaFiada16.png");

            CreateSplitButton(application, "JFS-Alvenaria", "Blocos", "EdicaoDeNosSplit", "Edição de Nós",
                ("EdicaoDeNosButton", "Edição\nde Nós", "JFSForge.Revit.Commands.EdicaoDeNosCommand",
                    "Clique duas paredes: a amarração dos nós entre elas é invertida (no T e na cruz o 54 troca de parede) e as paredes são refeitas. Se não se encontram, inverte os nós de cada uma com a parede que liga as duas",
                    "EdicaoDeNos32.png", "EdicaoDeNos16.png"),
                ("EdicaoDeNosEmSequenciaButton", "Edição de Nós\nem sequência", "JFSForge.Revit.Commands.EdicaoDeNosEmSequenciaCommand",
                    "Clique várias paredes, Esc termina: os nós entre cada parede e a seguinte (e os que fecham entre as clicadas) são invertidos um atrás do outro",
                    "EdicaoDeNosEmSequencia32.png", "EdicaoDeNosEmSequencia16.png"));

            CreateButton(application, "JFS-Alvenaria", "Blocos", "CompletarFiadasButton",
                "Completar\nFiadas", "JFSForge.Revit.Commands.CompletarFiadasCommand",
                "Repete a 1ª e a 2ª fiada até o topo das paredes selecionadas; a sobra vira uma fiada especial (BLOCO11 ou bloco de ajuste)",
                "CompletarFiadas32.png", "CompletarFiadas16.png");

            CreateButton(application, "JFS-Alvenaria", "Blocos", "LimparParedeButton",
                "Limpar\nParede", "JFSForge.Revit.Commands.LimparParedeCommand",
                "Apaga todos os blocos (todas as fiadas) das paredes selecionadas; os blocos das vizinhas ficam",
                "LimparParede32.png", "LimparParede16.png");

            CreateButton(application, "JFS-Alvenaria", "Blocos", "CompatibilizadorBlocosButton",
                "Compatibilizar", "JFSForge.Revit.Commands.CompatibilizadorBlocos",
                "Verifica aberturas nas paredes e compatibiliza os blocos que ficam parcialmente atravessados",
                "CompatibilizarBlocos32.png", "CompatibilizarBlocos16.png");

            CreateButton(application, "JFS-Alvenaria", "Blocos", "AcompanharButton",
                "Acompanhar", "JFSForge.Revit.Commands.AcompanharCommand",
                "Acompanha o quantitativo de blocos do modelo ao longo do tempo e liga/desliga os blocos em uso (entre nós e pontas soltas)",
                "Acompanhar32.png", "Acompanhar16.png");

            CreateButton(application, "JFS-Alvenaria", "Blocos", "ConfigurarPrimeiraFiadaButton",
                "Configurar", "JFSForge.Revit.Commands.ConfigurarPrimeiraFiadaCommand",
                "Configurações das fiadas: encontros, fora do módulo, portas e janelas, otimização, fiada, catálogo e avançado",
                "ConfigurarPrimeiraFiada32.png", "ConfigurarPrimeiraFiada16.png");

            CreateButton(application, "JFS-Alvenaria", "Aço", "ArmadorDeParedesButton",
                "Aço Horizontal\nGeral", "JFSForge.Revit.Commands.ArmadorDeParedes",
                "Calcula e cria o aço horizontal de cintas, vergas e contravergas de todas as paredes do modelo, em casos por altura",
                "ArmadorDeParedes32.png", "ArmadorDeParedes16.png");

            CreateButton(application, "JFS-Alvenaria", "Aço", "ArmadorDeParedesSelecaoButton",
                "Aço Horizontal\nSeleção", "JFSForge.Revit.Commands.ArmadorDeParedesSelecao",
                "Arma só as paredes selecionadas: abre o Armador com os casos delas (as mesmas cintas e vergas do Geral)",
                "ArmadorDeParedesSelecao32.png", "ArmadorDeParedesSelecao16.png");

            CreateButton(application, "JFS-Alvenaria", "Aço", "LimparAcoHorizontalButton",
                "Limpar Aço\nHorizontal", "JFSForge.Revit.Commands.LimparAcoHorizontalCommand",
                "Apaga o aço horizontal das paredes selecionadas e põe SP_CANALETA = 0 nos blocos delas (o mesmo Limpar armações da janela do Armador)",
                "LimparAcoHorizontal32.png", "LimparAcoHorizontal16.png");

            CreateButton(application, "JFS-Alvenaria", "Aço", "BarraEntreBlocosButton",
                "Barra Entre\nBlocos", "JFSForge.Revit.Commands.BarraHorizontalEntreBlocosCommand",
                "Cria uma barra de aço horizontal entre dois blocos selecionados, com dobras opcionais e marcação de canaleta",
                "ArmadorDeParedes32.png", "ArmadorDeParedes16.png");

            CreateButton(application, "JFS-Alvenaria", "Aço", "GrauteadorButton",
                "Grautear\nPilaretes", "JFSForge.Revit.Commands.GrauteadorExternalCommand",
                "Cria pilaretes de graute vertical a partir de septos identificados nos blocos selecionados",
                "Grauteador32.png", "Grauteador16.png");

            CreateButton(application, "JFS-Alvenaria", "Aço", "GrautearPeloCadButton",
                "Pilarete\nAlvest", "JFSForge.Revit.Commands.GrautearPeloCadCommand",
                "Lê os blocos do Alvest importados no projeto e cria os grautes verticais nos septos correspondentes",
                "GrautearPeloCad32.png", "GrautearPeloCad16.png");

            CreateButton(application, "JFS-Alvenaria", "Aço", "QuantitativoPilaretesButton",
                "Quantitativo\nPilaretes", "JFSForge.Revit.Commands.QuantitativoPilaretesCommand",
                "Quantitativo de aço dos pilaretes — real (MINIMO) e simulado por bitola, com cores e filtros por grupo",
                "QuantitativoPilaretes32.png", "QuantitativoPilaretes16.png");

            CreateButton(application, "JFS-Alvenaria", "Renumerar Aço Horizontal", "RenumerarGeralButton",
                "Renumerar\nGeral", "JFSForge.Revit.Commands.RenumerarGeralCommand",
                "Refaz o código e a numeração de todo o aço horizontal, em sequência única por coordenada",
                "RenumerarGeral32.png", "RenumerarGeral16.png");

            CreateButton(application, "JFS-Alvenaria", "Renumerar Aço Horizontal", "RenumerarGeralPorParedeButton",
                "Renumerar\nPor Parede", "JFSForge.Revit.Commands.RenumerarGeralPorParedeCommand",
                "Refaz o código e a numeração de todo o aço horizontal, reiniciando em 1 a cada parede",
                "RenumerarPorParede32.png", "RenumerarPorParede16.png");

            CreateButton(application, "JFS-Alvenaria", "Renumerar Aço Horizontal", "RenumerarAlteradosButton",
                "Só Alterados\nGeral", "JFSForge.Revit.Commands.RenumerarAlteradosCommand",
                "Mantém o número das barras cujo código não mudou, em sequência única por coordenada",
                "SoAlteradosGeral32.png", "SoAlteradosGeral16.png");

            CreateButton(application, "JFS-Alvenaria", "Renumerar Aço Horizontal", "RenumerarAlteradosPorParedeButton",
                "Só Alterados\nPor Parede", "JFSForge.Revit.Commands.RenumerarAlteradosPorParedeCommand",
                "Mantém o número das barras cujo código não mudou, reiniciando em 1 a cada parede",
                "SoAlteradosPorParede32.png", "SoAlteradosPorParede16.png");

            // O texto dos atalhos só some pela API do ribbon (AdWindows): agora e de novo quando o Revit terminar de abrir.
            EsconderTextos();
            application.ControlledApplication.ApplicationInitialized += (_, _) => EsconderTextos();

            // Parede de referência apagada: pergunta na hora se apaga a elevação ou vincula outra parede.
            JFSForge.Revit.Services.Elevacoes.VigiaDeParedesApagadas.Registrar(application);
            JFSForge.Revit.Services.Elevacoes.VigiaDoFiltroDeDetalhes.Registrar(application);
            JFSForge.Revit.Services.Agrupador.RecuperacaoDaEdicao.Registrar(application);
            JFSForge.Revit.Services.Agrupador.DisponibilidadeDoEditor.Registrar(application);

            CreateButton(application, "JFS-Alvenaria", "Filtros DWG", "AtivarFiltrosDWGButton",
                "Ativar", "JFSForge.Revit.Commands.AtivarFiltrosDWGCommand",
                "Ativa filtros que começam com 'DWG' em todos os View Templates que controlam o parâmetro Filters",
                "AtivarFiltrosDWG32.png", "AtivarFiltrosDWG16.png");

            CreateButton(application, "JFS-Alvenaria", "Filtros DWG", "DesativarFiltrosDWGButton",
                "Desativar", "JFSForge.Revit.Commands.DesativarFiltrosDWGCommand",
                "Desativa filtros que começam com 'DWG' em todos os View Templates que controlam o parâmetro Filters",
                "DesativarFiltrosDWG32.png", "DesativarFiltrosDWG16.png");

            CreateButton(application, "JFS-Alvenaria", "Tags", "AplicadorDeTagsButton",
                "Aplicador\nde Tags", "JFSForge.Revit.Commands.AplicadorDeTagsCommand",
                "Aplica tags em janelas, portas, aço horizontal, vigas e pilares em vistas de elevação, cortes e plantas",
                "AplicadorDeTags32.png", "AplicadorDeTags16.png");

            CreateButton(application, "JFS-Concreto", "Estrutura", "UnirElementosEstruturaisConcretoButton",
                "Unir\nEstrutura", "JFSForge.Revit.Commands.UnirElementosEstruturaisCommand",
                "Une blocos de fundação, pilares, vigas e lajes na ordem de prioridade: Bloco de fundação > Pilar > Viga > Laje",
                "UnirElementosEstruturais32.png", "UnirElementosEstruturais16.png");

            CreateButton(application, "JFS-Concreto", "Estrutura", "NiveisPisosVigasButton",
                "Níveis de\nPisos e Vigas", "JFSForge.Revit.Commands.NiveisPisosVigasCommand",
                "Agrupa pisos e vigas pela cota de topo (a partir do ponto base, configurável): cota de nível num representante de cada nível na planta ativa, um filtro colorido por nível e a legenda. Configurações guardadas no projeto",
                "NiveisPisosVigas32.png", "NiveisPisosVigas16.png");
        }
        catch (System.Exception ex)
        {
            TaskDialog.Show("JFS Forge - Erro no OnStartup", ex.ToString());
        }

        return Result.Succeeded;
    }

    public Result OnShutdown(UIControlledApplication application)
    {
        // Fim de teste: a última sessão rodou normal; ao sair, se a data venceu (e não há licença), remove o plugin.
        Seguranca.PortaoDeSeguranca.AoEncerrar();
        return Result.Succeeded;
    }

    private static void CreateRibbonTab(UIControlledApplication application, string tabName)
    {
        try
        {
            application.CreateRibbonTab(tabName);
        }
        catch (Autodesk.Revit.Exceptions.ArgumentException)
        {
            // Aba já existe - ignora
        }
    }

    private static PushButton? CreateButton(
        UIControlledApplication application,
        string tabName,
        string panelName,
        string buttonName,
        string buttonText,
        string commandClassName,
        string toolTip,
        string? largeImageFile = null,
        string? smallImageFile = null)
    {
        var panel = GetOrCreatePanel(application, tabName, panelName);

        var buttonData = new PushButtonData(
            buttonName,
            buttonText,
            Assembly.GetExecutingAssembly().Location,
            commandClassName
        );

        buttonData.ToolTip = toolTip;

        if (largeImageFile is not null)
            buttonData.LargeImage = LoadImage(largeImageFile);

        if (smallImageFile is not null)
            buttonData.Image = LoadImage(smallImageFile);

        return panel.AddItem(buttonData) as PushButton;
    }

    /// <summary>Botão com lista (split button): cada item é um comando; o último usado fica em cima.</summary>
    private static void CreateSplitButton(
        UIControlledApplication application,
        string tabName,
        string panelName,
        string splitName,
        string splitText,
        params (string Name, string Text, string CommandClassName, string ToolTip, string LargeImageFile, string SmallImageFile)[] items)
    {
        var panel = GetOrCreatePanel(application, tabName, panelName);
        var splitButton = (SplitButton)panel.AddItem(new SplitButtonData(splitName, splitText));
        splitButton.IsSynchronizedWithCurrentItem = true;

        foreach (var item in items)
        {
            var buttonData = new PushButtonData(item.Name, item.Text, Assembly.GetExecutingAssembly().Location, item.CommandClassName)
            {
                ToolTip = item.ToolTip,
                LargeImage = LoadImage(item.LargeImageFile),
                Image = LoadImage(item.SmallImageFile),
            };
            splitButton.AddPushButton(buttonData);
        }
    }

    /// <summary>Botões cujo texto o ribbon esconde (só o ícone fica à vista).</summary>
    private static readonly HashSet<string> SemTexto = new();

    /// <summary>
    /// Três botões empilhados numa coluna, só com o ícone pequeno. O Revit exige texto no botão (recusa vazio, espaços
    /// e até espaço de largura zero): o botão nasce com o nome — que vira o título do tooltip — e o texto é escondido
    /// depois em <see cref="EsconderTextos"/>.
    /// </summary>
    private static void CreateStackedIconButtons(
        UIControlledApplication application,
        string tabName,
        string panelName,
        params (string Name, string Text, string CommandClassName, string ToolTip, string LargeImageFile, string SmallImageFile)[] items)
    {
        var panel = GetOrCreatePanel(application, tabName, panelName);
        var dados = items.Select(item => new PushButtonData(item.Name, item.Text, Assembly.GetExecutingAssembly().Location, item.CommandClassName)
        {
            ToolTip = item.ToolTip,
            LargeImage = LoadImage(item.LargeImageFile),
            Image = LoadImage(item.SmallImageFile),
        }).ToArray();

        panel.AddStackedItems(dados[0], dados[1], dados[2]);
        foreach (var item in items)
            SemTexto.Add(item.Name);
    }

    /// <summary>
    /// Esconde o texto dos botões de <see cref="SemTexto"/> pelo ribbon do Revit (AdWindows): a API do Revit não tem
    /// isso. O Id de um botão de add-in termina em "%NomeDoBotão". Se algo falhar, o botão só continua com o texto.
    /// </summary>
    private static void EsconderTextos()
    {
        try
        {
            if (Autodesk.Windows.ComponentManager.Ribbon is not { } ribbon)
                return;

            foreach (var aba in ribbon.Tabs)
                foreach (var painel in aba.Panels)
                    EsconderTextos(painel.Source.Items);
        }
        catch (Exception)
        {
            // Só aparência: o atalho funciona com o texto à vista.
        }
    }

    private static void EsconderTextos(IEnumerable<Autodesk.Windows.RibbonItem> itens)
    {
        foreach (var item in itens)
        {
            switch (item)
            {
                case Autodesk.Windows.RibbonRowPanel linha:
                    EsconderTextos(linha.Items);
                    break;
                case Autodesk.Windows.RibbonButton botao when botao.Id is { } id && SemTexto.Any(nome => id.EndsWith("%" + nome, StringComparison.Ordinal)):
                    botao.ShowText = false;
                    break;
            }
        }
    }

    private static RibbonPanel GetOrCreatePanel(UIControlledApplication application, string tabName, string panelName)
    {
        var panels = application.GetRibbonPanels(tabName);
        var panelExistente = panels.FirstOrDefault(p => p.Name == panelName);

        return panelExistente ?? application.CreateRibbonPanel(tabName, panelName);
    }

    private static BitmapImage LoadImage(string fileName)
    {
        var assemblyFolder = System.IO.Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        var imagePath = System.IO.Path.Combine(assemblyFolder!, "Resources", fileName);

        return new BitmapImage(new System.Uri(imagePath, System.UriKind.Absolute));
    }
}