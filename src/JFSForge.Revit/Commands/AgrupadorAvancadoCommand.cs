using System.Text;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using JFSForge.Core.Agrupador;
using JFSForge.Revit.Application;
using JFSForge.Revit.Domain.SelectionFilters;
using JFSForge.Revit.Services.Agrupador;
using JFSForge.Revit.Services.PrimeiraFiada;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// Agrupador avançado (docs/agrupador.md, fase 2): liga/desliga no projeto (G1, desligado por padrão), confere os
    /// pré-requisitos (G2) e mostra os grupos (instâncias, espelhadas, divergentes com o motivo). Não há mestra (09/12).
    /// O "Agrupar elementos" antigo não muda.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    internal class AgrupadorAvancadoCommand : IExternalCommand
    {
        private const string Titulo = "Agrupador avançado";

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            if (!ControleExpiracao.EstaValido())
            {
                TaskDialog.Show("JFS Forge - Versão Expirada", ControleExpiracao.ObterMensagemExpiracao());
                return Result.Failed;
            }

            var documentoDaInterface = commandData.Application.ActiveUIDocument;
            var documento = documentoDaInterface.Document;
            var dados = RepositorioDoAgrupador.Carregar(documento);
            var configuracao = RepositorioDeConfiguracao.Carregar(documento).Configuracao;
            var leitura = LeitorDeFamilias.Ler(documento, configuracao, dados);

            if (!dados.Ligado)
                return OfertarLigar(documentoDaInterface, leitura);

            var painel = new TaskDialog(Titulo)
            {
                MainInstruction = "Agrupador avançado: ligado",
                MainContent = Resumo(leitura),
                ExpandedContent = Detalhes(leitura),
                CommonButtons = TaskDialogCommonButtons.Close,
            };
            var bloqueadas = leitura.ComRepeticao.Where(f => f.Avaliada.Bloqueada).ToList();
            if (bloqueadas.Count > 0)
                painel.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Ver as paredes divergentes", $"{bloqueadas.Count} grupo(s) bloqueado(s) até serem resolvidos");
            painel.AddCommandLink(TaskDialogCommandLinkId.CommandLink3, "Desligar o agrupador", "As ferramentas voltam a tratar cada parede como única; nada é apagado");

            switch (painel.Show())
            {
                case TaskDialogResult.CommandLink1:
                    PortaoDoAgrupador.AvisarBloqueio(documentoDaInterface, bloqueadas, Titulo);
                    break;
                case TaskDialogResult.CommandLink3:
                    if (SessaoDeEdicao.Ativa != null)
                    {
                        TaskDialog.Show(Titulo, "O editor de grupos está aberto: feche-o (Sair na colmeia ou o botão Editando) antes de desligar o agrupador.");
                        break;
                    }
                    RepositorioDoAgrupador.Alterar(documento, "Agrupador · desligar", d => d.Ligado = false);
                    TaskDialog.Show(Titulo, "Agrupador avançado desligado neste projeto. O editor de grupos fica bloqueado até ligar de novo.");
                    break;
            }
            return Result.Succeeded;
        }

        private static Result OfertarLigar(UIDocument documentoDaInterface, LeituraDoAgrupador leitura)
        {
            var documento = documentoDaInterface.Document;
            var conferencia = PreRequisitosDoAgrupador.Conferir(documento, leitura);

            var pergunta = new TaskDialog(Titulo)
            {
                MainInstruction = "Agrupador avançado: desligado",
                MainContent = "Paredes iguais (grupos de modelo com uma parede e as aberturas dela) passam a compartilhar o " +
                              "trabalho: no editor de grupos, edita-se qualquer uma e as outras recebem a cópia.\n\n" + Resumo(leitura),
                ExpandedContent = string.Join("\n", conferencia.Informacoes),
                CommonButtons = TaskDialogCommonButtons.Close,
            };
            if (conferencia.PodeLigar)
                pergunta.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Ligar neste projeto");
            else
                pergunta.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, "Selecionar as paredes sem elevação",
                    $"{conferencia.ParedesSemElevacao.Count} parede(s) estrutural(is) sem elevação vinculada — toda parede precisa ter uma antes de ligar");

            switch (pergunta.Show())
            {
                case TaskDialogResult.CommandLink1:
                    RepositorioDoAgrupador.Alterar(documento, "Agrupador · ligar", d => d.Ligado = true);
                    TaskDialog.Show(Titulo, "Agrupador avançado ligado neste projeto: o editor de grupos (botão Edição) está liberado.\n\n" + Resumo(leitura));
                    return Result.Succeeded;
                case TaskDialogResult.CommandLink2:
                    documentoDaInterface.Selection.SetElementIds(conferencia.ParedesSemElevacao);
                    documentoDaInterface.ShowElements(conferencia.ParedesSemElevacao);
                    return Result.Succeeded;
                default:
                    return Result.Cancelled;
            }
        }

        private static string Resumo(LeituraDoAgrupador leitura)
        {
            var texto = new StringBuilder();
            var familias = leitura.ComRepeticao.ToList();
            if (familias.Count == 0)
            {
                texto.Append("Nenhum grupo com repetições encontrado.");
            }
            else
            {
                var paredes = familias.Sum(f => f.Avaliada.Paredes.Count);
                var bloqueadas = familias.Count(f => f.Avaliada.Bloqueada);
                texto.Append($"{familias.Count} grupo(s) com repetições, {paredes} paredes.");
                texto.Append(bloqueadas > 0 ? $" {bloqueadas} bloqueado(s) por parede divergente." : " Nenhuma divergência.");
            }

            var semRepeticao = leitura.Familias.Where(f => f.Avaliada.SemRepeticoes).Select(f => f.Nome).ToList();
            if (semRepeticao.Count > 0)
                texto.Append($"\n\nGrupos com uma instância só (parede única): {string.Join(", ", semRepeticao.Take(8))}{(semRepeticao.Count > 8 ? "…" : "")}");

            // Por que um grupo não virou família: fica à vista, não escondido nos detalhes.
            if (leitura.GruposIgnorados.Count > 0)
                texto.Append("\n\nGrupos que não servem (tratados como paredes únicas):\n" +
                             string.Join("\n", leitura.GruposIgnorados.Take(8)) + (leitura.GruposIgnorados.Count > 8 ? "\n…" : ""));

            texto.Append("\n\nServe como grupo: grupo de modelo com exatamente 1 parede estrutural (Comentário de tipo " +
                         "\"Estrutural\") e, além dela, só as portas e janelas hospedadas nela. As cópias (inclusive espelhadas) " +
                         "precisam ser instâncias do mesmo tipo de grupo.");
            return texto.ToString();
        }

        private static string Detalhes(LeituraDoAgrupador leitura)
        {
            var texto = new StringBuilder();
            foreach (var familia in leitura.ComRepeticao)
            {
                var a = familia.Avaliada;
                var espelhadas = a.Paredes.Count(p => p.Estado != EstadoDaParede.Divergente && p.Espelhada);
                texto.Append($"• {familia.Nome}: {a.Paredes.Count} instância(s)");
                if (espelhadas > 0)
                    texto.Append($" ({espelhadas} espelhada(s))");
                texto.AppendLine();
                foreach (var divergente in a.Divergentes)
                    texto.AppendLine($"    ✕ {divergente.Id}: {string.Join(" ", divergente.Divergencias)}");
            }
            if (leitura.GruposIgnorados.Count > 0)
                texto.AppendLine().AppendLine("Grupos tratados como paredes únicas:").AppendLine(string.Join("\n", leitura.GruposIgnorados));
            return texto.ToString();
        }
    }
}
