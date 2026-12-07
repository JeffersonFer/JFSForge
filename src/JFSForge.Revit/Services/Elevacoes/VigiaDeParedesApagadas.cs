using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using JFSForge.Revit.Commands;

namespace JFSForge.Revit.Services.Elevacoes
{
    /// <summary>
    /// Pergunta, logo depois que uma parede de referência é apagada, o que fazer com a elevação dela: vincular outra
    /// parede, apagar a elevação ou decidir depois no Gerenciador. O DocumentChanged só olha os IDs apagados (barato) e
    /// só lê os vínculos quando há algo apagado; a pergunta vem num ExternalEvent, onde o Revit deixa mostrar diálogo,
    /// escolher a parede e mudar o modelo. Desfazer e refazer não perguntam.
    /// </summary>
    internal static class VigiaDeParedesApagadas
    {
        private static readonly PerguntaDeParedeApagada Pergunta = new();
        private static ExternalEvent? _evento;

        public static void Registrar(UIControlledApplication application)
        {
            _evento = ExternalEvent.Create(Pergunta);
            application.ControlledApplication.DocumentChanged += AoMudar;
        }

        private static void AoMudar(object? sender, DocumentChangedEventArgs e)
        {
            try
            {
                if (e.Operation != UndoOperation.TransactionCommitted)
                    return;
                var apagados = e.GetDeletedElementIds();
                if (apagados.Count == 0 || e.GetDocument() is not { IsFamilyDocument: false } doc)
                    return;

                var elevacoes = RepositorioDeElevacoes.Carregar(doc)
                    .QuePerderamAReferencia(apagados.Select(id => id.Value))
                    .Select(conjunto => conjunto.Elevacao!.Value)
                    .ToList();
                if (elevacoes.Count == 0)
                    return;

                Pergunta.Pendentes.Add((doc, elevacoes));
                _evento?.Raise();
            }
            catch (Exception)
            {
                // Só um aviso: a elevação continua no Gerenciador para decidir depois.
            }
        }
    }

    /// <summary>A pergunta sobre as elevações que perderam a parede de referência (no documento ativo).</summary>
    internal sealed class PerguntaDeParedeApagada : IExternalEventHandler
    {
        public List<(Document Documento, List<long> Elevacoes)> Pendentes { get; } = new();

        public void Execute(UIApplication app)
        {
            var pendentes = Pendentes.ToList();
            Pendentes.Clear();
            var uidoc = app.ActiveUIDocument;

            foreach (var (doc, ids) in pendentes)
            {
                // Outro documento ativo: fica para o Gerenciador daquele projeto.
                if (uidoc?.Document is not { } ativo || !ativo.Equals(doc) || !doc.IsValidObject)
                    continue;

                var dados = RepositorioDeElevacoes.Carregar(doc);
                var elevacoes = ids.Distinct()
                    .Select(id => ServicoDeElevacoes.ElevacaoSemParede(doc, dados, id))
                    .OfType<ViewSection>()
                    .ToList();
                if (elevacoes.Count == 0)
                    continue;

                try
                {
                    if (PerguntarEFazer(uidoc, elevacoes) is { } resultado)
                        DialogosDeElevacoes.Mostrar(resultado);
                }
                catch (Autodesk.Revit.Exceptions.OperationCanceledException)
                {
                    // Esc ao escolher a parede: fica para decidir no Gerenciador.
                }
                catch (Exception e)
                {
                    DialogosDeElevacoes.Mostrar(ResultadoDeElevacoes.Erro("Não foi possível concluir", new[] { e.Message }));
                }
            }

            GerenciadorDeElevacoesCommand.AtualizarJanelaAberta();
        }

        public string GetName() => "Elevações · parede apagada";

        /// <summary>Uma elevação: vincular outra parede, apagar ou depois. Várias: apagar todas ou depois. Null = depois.</summary>
        private static ResultadoDeElevacoes? PerguntarEFazer(UIDocument uidoc, List<ViewSection> elevacoes)
        {
            var doc = uidoc.Document;
            var nomes = elevacoes.Select(vista => vista.Name).ToList();
            var dialogo = new TaskDialog(DialogosDeElevacoes.Titulo)
            {
                MainInstruction = elevacoes.Count == 1
                    ? $"A elevação {nomes[0]} ficou sem a parede"
                    : $"{elevacoes.Count} elevações ficaram sem a parede",
                MainContent = elevacoes.Count == 1
                    ? "A parede de referência dela foi apagada."
                    : $"A parede de referência delas foi apagada: {OperacoesDeElevacoes.Resumir(nomes)}.",
                FooterText = "Decidindo depois, elas ficam no Gerenciador de Elevações com as mesmas opções.",
                CommonButtons = TaskDialogCommonButtons.None,
            };

            if (elevacoes.Count == 1)
                dialogo.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Vincular outra parede",
                    "Escolha no Revit a parede que a elevação passa a mostrar (as outras paredes dela continuam).");
            dialogo.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, elevacoes.Count == 1 ? "Apagar a elevação" : $"Apagar as {elevacoes.Count} elevações",
                "A vista e o marcador saem do modelo (Desfazer no Revit volta).");
            dialogo.AddCommandLink(TaskDialogCommandLinkId.CommandLink3, "Decidir depois", "Nada muda agora.");
            dialogo.DefaultButton = TaskDialogResult.CommandLink3;

            switch (dialogo.Show())
            {
                case TaskDialogResult.CommandLink1:
                    var vista = elevacoes[0];
                    var parede = SelecaoDeElevacoes.EscolherParede(uidoc, $"Selecione a parede da elevação {vista.Name}");
                    var operacao = OperacoesDeElevacoes.ParaVincularParede(doc, parede.Id.Value, vista.Id.Value);
                    var plano = OperacoesDeElevacoes.PlanejarAnexo(doc, operacao);
                    return plano.Pergunta && !DialogosDeElevacoes.ConfirmarAnexo(plano)
                        ? null
                        : OperacoesDeElevacoes.Anexar(doc, uidoc.ActiveView, operacao);
                case TaskDialogResult.CommandLink2:
                    return OperacoesDeElevacoes.ApagarElevacoes(doc, elevacoes.Select(item => item.Id.Value).ToList());
                default:
                    return null;
            }
        }
    }
}
