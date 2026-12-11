using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Revit.Services.Elevacoes;
using JFSForge.Revit.Application;
using JFSForge.Revit.Services.Agrupador;
using JFSForge.Revit.Services.PrimeiraFiada;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// "Edição" do painel Grupos: abre o editor de grupos do agrupador avançado (docs/agrupador.md, G11). Fica aberto até
    /// o Sair; edita-se qualquer instância de qualquer grupo (não há mestra), o OK replica a última editada de cada grupo
    /// e o Cancelar restaura. Grupo com parede divergente fica fora (avisado): o usuário resolve, o código não conserta.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    public class EditarGrupoCommand : IExternalCommand
    {
        private const string Titulo = "Editor de grupos";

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
            if (!dados.Ligado)
            {
                TaskDialog.Show(Titulo, "O agrupador avançado está desligado neste projeto. Ligue em Grupos › Agrupador avançado.");
                return Result.Cancelled;
            }
            if (SessaoDeEdicao.Ativa is { } ativa)
            {
                // O botão é um interruptor: com o editor aberto ("Editando"), clicar = Sair (pergunta se houver pendências).
                // Já estamos no contexto da API: roda direto, sem ExternalEvent — é a saída que sempre funciona.
                ativa.Executar(commandData.Application, AcaoDaSessao.Sair, null);
                return Result.Succeeded;
            }

            var configuracao = RepositorioDeConfiguracao.Carregar(documento).Configuracao;
            var leitura = LeitorDeFamilias.Ler(documento, configuracao, dados);

            // Os pré-requisitos (G2) são conferidos de novo a cada abertura: o projeto pode ter mudado depois do "Ligar".
            var conferencia = PreRequisitosDoAgrupador.Conferir(documento, leitura);
            if (!conferencia.PodeLigar)
            {
                var aviso = new TaskDialog(Titulo)
                {
                    MainInstruction = $"{conferencia.ParedesSemElevacao.Count} parede(s) estrutural(is) sem elevação vinculada",
                    MainContent = "Toda parede precisa de uma elevação vinculada para o editor abrir (pré-requisito do agrupador). " +
                                  "Crie ou vincule no Gerenciador de elevações.",
                    CommonButtons = TaskDialogCommonButtons.Close,
                };
                aviso.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Selecionar as paredes sem elevação");
                if (aviso.Show() == TaskDialogResult.CommandLink1)
                {
                    documentoDaInterface.Selection.SetElementIds(conferencia.ParedesSemElevacao);
                    documentoDaInterface.ShowElements(conferencia.ParedesSemElevacao);
                }
                return Result.Cancelled;
            }

            var familias = leitura.ComRepeticao.ToList();
            if (familias.Count == 0)
            {
                TaskDialog.Show(Titulo, "Nenhum grupo com repetições neste projeto.");
                return Result.Cancelled;
            }

            var bloqueadas = familias.Where(f => f.Avaliada.Bloqueada).ToList();
            if (bloqueadas.Count > 0)
            {
                var aviso = new TaskDialog(Titulo)
                {
                    MainInstruction = $"{bloqueadas.Count} grupo(s) com parede divergente",
                    MainContent = "Esses grupos ficam fora do editor (não são replicados) até você resolver: desagrupar a " +
                                  "divergente ou torná-la um grupo próprio.\n\n" +
                                  string.Join("\n\n", bloqueadas.Select(f => PortaoDoAgrupador.DescreverDivergencias(NomesDasParedes.Do(documento), f))),
                    CommonButtons = TaskDialogCommonButtons.Cancel,
                };
                aviso.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Editar os outros grupos");
                aviso.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, "Ir até as paredes divergentes");
                switch (aviso.Show())
                {
                    case TaskDialogResult.CommandLink1:
                        break;
                    case TaskDialogResult.CommandLink2:
                        var ids = bloqueadas
                            .SelectMany(f => f.Avaliada.Divergentes.Select(d => f.GrupoDaParede.TryGetValue(d.Id, out var g) ? g.Id : new ElementId(long.Parse(d.Id))))
                            .ToList();
                        documentoDaInterface.Selection.SetElementIds(ids);
                        documentoDaInterface.ShowElements(ids);
                        return Result.Cancelled;
                    default:
                        return Result.Cancelled;
                }
            }

            if (SessaoDeEdicao.Iniciar(commandData.Application, configuracao) is { } motivo)
            {
                TaskDialog.Show(Titulo, motivo);
                return Result.Cancelled;
            }
            return Result.Succeeded;
        }
    }
}
