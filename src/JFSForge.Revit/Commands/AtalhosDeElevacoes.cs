using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Core.Elevacoes;
using JFSForge.Revit.Application;
using JFSForge.Revit.Services.Elevacoes;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// Atalho do ribbon para uma operação do Gerenciador de Elevações, sem abrir a janela: confirma o que for em massa,
    /// faz a operação de <see cref="OperacoesDeElevacoes"/>, mostra o resultado e, se o Gerenciador estiver aberto,
    /// faz ele reler o projeto. Opções, tipos e prefixos usados são os gravados pelo Gerenciador.
    /// </summary>
    internal abstract class AtalhoDeElevacoes : IExternalCommand
    {
        protected const string Titulo = DialogosDeElevacoes.Titulo;

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            if (!ControleExpiracao.EstaValido())
            {
                TaskDialog.Show("JFS Forge - Versão Expirada", ControleExpiracao.ObterMensagemExpiracao());
                return Result.Failed;
            }

            var uidoc = commandData.Application.ActiveUIDocument;
            if (uidoc?.Document is not { IsFamilyDocument: false })
            {
                TaskDialog.Show(Titulo, "Abra um projeto para trabalhar com as elevações.");
                return Result.Cancelled;
            }

            try
            {
                if (Fazer(uidoc) is { } resultado)
                    DialogosDeElevacoes.Mostrar(resultado);
                return Result.Succeeded;
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                return Result.Cancelled; // Esc numa seleção
            }
            catch (Exception e)
            {
                DialogosDeElevacoes.Mostrar(ResultadoDeElevacoes.Erro("Não foi possível concluir", new[] { e.Message }));
                return Result.Cancelled;
            }
            finally
            {
                GerenciadorDeElevacoesCommand.AtualizarJanelaAberta();
            }
        }

        /// <summary>Faz o atalho; null = nada a mostrar (o usuário desistiu).</summary>
        protected abstract ResultadoDeElevacoes? Fazer(UIDocument uidoc);

        /// <summary>Pergunta antes de uma operação em massa. True = seguir.</summary>
        protected static bool Confirmar(string pergunta, string explicacao, string botao)
        {
            var dialogo = new TaskDialog(Titulo)
            {
                MainInstruction = pergunta,
                MainContent = explicacao,
                CommonButtons = TaskDialogCommonButtons.Cancel,
            };
            dialogo.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, botao);
            dialogo.DefaultButton = TaskDialogResult.CommandLink1; // o Revit só aceita o padrão depois do botão existir
            return dialogo.Show() == TaskDialogResult.CommandLink1;
        }

    }

    /// <summary>Diálogos do Revit das elevações, usados pelos atalhos e pelo aviso de parede apagada.</summary>
    internal static class DialogosDeElevacoes
    {
        public const string Titulo = "JFS Forge - Elevações";

        /// <summary>O resultado de uma operação (até 20 linhas).</summary>
        public static void Mostrar(ResultadoDeElevacoes resultado)
        {
            const int maximo = 20;
            var linhas = resultado.Detalhes.Take(maximo).ToList();
            if (resultado.Detalhes.Count > maximo)
                linhas.Add($"… e mais {resultado.Detalhes.Count - maximo}.");

            new TaskDialog(Titulo)
            {
                MainInstruction = resultado.Titulo,
                MainContent = string.Join("\n", linhas),
                MainIcon = resultado.Tom switch
                {
                    "sucesso" => TaskDialogIcon.TaskDialogIconInformation,
                    "aviso" => TaskDialogIcon.TaskDialogIconWarning,
                    _ => TaskDialogIcon.TaskDialogIconError,
                },
            }.Show();
        }

        /// <summary>Uma pergunta para todas as paredes anexadas que já têm elevação: apagar e anexar, ou cancelar.</summary>
        public static bool ConfirmarAnexo(PlanoDeAnexo plano)
        {
            var linhas = plano.Linhas.Take(20).Select(linha => $"• {linha}").ToList();
            if (plano.Linhas.Count > 20)
                linhas.Add($"… e mais {plano.Linhas.Count - 20}.");

            var dialogo = new TaskDialog(Titulo)
            {
                MainInstruction = plano.Titulo,
                MainContent = string.Join("\n", linhas),
                FooterText = "Desfazer no Revit volta tudo.",
                CommonButtons = TaskDialogCommonButtons.Cancel,
            };
            dialogo.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, plano.RotuloDeConfirmar, "As paredes passam para a elevação da principal.");
            dialogo.DefaultButton = TaskDialogResult.CommandLink1; // o Revit só aceita o padrão depois do botão existir
            return dialogo.Show() == TaskDialogResult.CommandLink1;
        }
    }

    /// <summary>Cria todas as elevações que faltam (o "Criar todas" do Gerenciador).</summary>
    [Transaction(TransactionMode.Manual)]
    internal class CriarElevacoesCommand : AtalhoDeElevacoes
    {
        protected override ResultadoDeElevacoes? Fazer(UIDocument uidoc)
        {
            var doc = uidoc.Document;
            var dados = RepositorioDeElevacoes.Carregar(doc);
            var faltam = GestaoDeElevacoes.ElevacoesQueFaltam(doc, dados);
            if (faltam == 0)
                return ResultadoDeElevacoes.Sucesso("Todas as paredes já têm elevação");
            if (GestaoDeElevacoes.Bloqueios(doc, dados).CriarTodas is { } bloqueio)
                return ResultadoDeElevacoes.Aviso("Ainda não dá para criar", new[] { bloqueio, "Resolva pelo Gerenciador de Elevações (Limpar e Vincular)." });

            var incluidas = dados.Categorias.Where(categoria => categoria.Incluir).Select(categoria => categoria.Nome.ToLowerInvariant()).ToList();
            var paredes = incluidas.Count == 1 ? $"parede {incluidas[0]}" : $"parede ({string.Join(", ", incluidas)})";
            return Confirmar($"Criar {faltam} elevação(ões)?",
                $"Uma para cada {paredes} que ainda não tem e para cada conjunto sem elevação, com o crop já ajustado. " +
                "O marcador vai na planta do pavimento de cada parede. Conexões de outra elevação e paredes com elevação sem vínculo não ganham outra.",
                "Criar todas")
                ? OperacoesDeElevacoes.CriarTodas(doc, uidoc.ActiveView)
                : null;
        }
    }

    /// <summary>
    /// Anexa paredes alinhadas à elevação de uma parede: a primeira escolhida é a principal (referência) e as demais, as
    /// conexões. Se a principal já é referência de um conjunto, as outras entram nele. Paredes anexadas que já têm
    /// elevação (de outro conjunto ou sem vínculo): uma pergunta só — apagar as elevações delas e anexar, ou cancelar.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    internal class AnexarParedesCommand : AtalhoDeElevacoes
    {
        protected override ResultadoDeElevacoes? Fazer(UIDocument uidoc)
        {
            var doc = uidoc.Document;
            var principal = SelecaoDeElevacoes.EscolherParede(uidoc, "Selecione a parede principal (o marcador fica do lado de dentro dela)");
            var dados = RepositorioDeElevacoes.Carregar(doc);
            var jaAnexadas = dados.ConjuntoDaParede(principal.Id.Value) is { } atual && atual.ParedeDeReferencia == principal.Id.Value
                ? atual.Paredes
                : new List<long>();

            var outras = SelecaoDeElevacoes.EscolherConexoes(uidoc, principal, jaAnexadas);
            if (outras.Count == 0)
                return null;

            var operacao = OperacoesDeElevacoes.ParaAnexar(dados, principal.Id.Value, outras);
            if (operacao.Paredes.Count == 0)
                return ResultadoDeElevacoes.Aviso("Nada a anexar", new[] { "As paredes escolhidas já estão anexadas a esta." });

            var plano = OperacoesDeElevacoes.PlanejarAnexo(doc, operacao);
            return plano.Pergunta && !DialogosDeElevacoes.ConfirmarAnexo(plano) ? null : OperacoesDeElevacoes.Anexar(doc, uidoc.ActiveView, operacao);
        }

    }

    /// <summary>Ajusta o crop das elevações selecionadas (ou da vista ativa, ou dos marcadores escolhidos).</summary>
    [Transaction(TransactionMode.Manual)]
    internal class AjustarCropCommand : AtalhoDeElevacoes
    {
        protected override ResultadoDeElevacoes? Fazer(UIDocument uidoc) =>
            OperacoesDeElevacoes.AjustarElevacoes(uidoc.Document, SelecaoDeElevacoes.ElevacoesEscolhidas(uidoc));
    }

    /// <summary>Liga ou desliga o contorno do crop em todas as elevações (com algum visível, desliga; com nenhum, liga).</summary>
    [Transaction(TransactionMode.Manual)]
    internal class AlternarCropCommand : AtalhoDeElevacoes
    {
        protected override ResultadoDeElevacoes? Fazer(UIDocument uidoc) => OperacoesDeElevacoes.AlternarCrops(uidoc.Document);
    }

    /// <summary>Apaga os marcadores de elevação vazios e arruma os vínculos com elemento excluído.</summary>
    [Transaction(TransactionMode.Manual)]
    internal class LimparElevacoesCommand : AtalhoDeElevacoes
    {
        protected override ResultadoDeElevacoes? Fazer(UIDocument uidoc)
        {
            var doc = uidoc.Document;
            var vazios = GestaoDeElevacoes.MarcadoresVazios(doc).Count;
            var quebrados = GestaoDeElevacoes.VinculosQuebrados(doc, RepositorioDeElevacoes.Carregar(doc));
            if (vazios + quebrados == 0)
                return ResultadoDeElevacoes.Sucesso("Nada a limpar", new[] { "Nenhum marcador vazio nem vínculo quebrado." });

            return Confirmar("Limpar as elevações?",
                $"{vazios} marcador(es) sem vista serão apagados e {quebrados} vínculo(s) com elevação ou parede excluída serão desfeitos. " +
                "Elevações e paredes que existem não são tocadas.",
                "Limpar")
                ? OperacoesDeElevacoes.Limpar(doc)
                : null;
        }
    }

    /// <summary>Renumera todas as elevações vinculadas, com o prefixo do tipo da parede (cada prefixo conta do 1).</summary>
    [Transaction(TransactionMode.Manual)]
    internal class RenumerarElevacoesCommand : AtalhoDeElevacoes
    {
        protected override ResultadoDeElevacoes? Fazer(UIDocument uidoc)
        {
            var doc = uidoc.Document;
            var dados = RepositorioDeElevacoes.Carregar(doc);
            var grupos = GestaoDeElevacoes.ElevacoesNumeradas(doc, dados)
                .GroupBy(item => item.Prefixo)
                .OrderBy(grupo => grupo.Key, StringComparer.Ordinal)
                .Select(grupo => $"{grupo.Key}1 a {grupo.Key}{grupo.Count()} ({string.Join(", ", grupo.Select(item => item.Tipo).Distinct())})")
                .ToList();
            if (grupos.Count == 0)
                return ResultadoDeElevacoes.Aviso("Nenhuma elevação para renumerar", new[] { "Crie as elevações pelo Gerenciador ou pelo atalho." });
            if (GestaoDeElevacoes.Bloqueios(doc, dados).Renumerar is { } bloqueio)
                return ResultadoDeElevacoes.Aviso("Ainda não dá para renumerar", new[] { bloqueio, "Resolva pelo Gerenciador de Elevações." });

            var explicacao = string.Join("\n", grupos);
            return Confirmar("Renumerar todas as elevações?",
                explicacao + "\nVale para o projeto inteiro, visíveis ou não nesta vista. Os prefixos por tipo ficam no Gerenciador.",
                "Renumerar")
                ? OperacoesDeElevacoes.Renumerar(doc)
                : null;
        }
    }
}
