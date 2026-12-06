using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using JFSForge.Revit.Application;
using JFSForge.UI.Windows;

namespace JFSForge.Revit.ExternalEventHandlers
{
    internal class RenumeradorDeElevacoesHandler : IHandlerDeJanela
    {
        public string Acao { get; set; } = string.Empty;
        public string Prefixo { get; set; } = "PAR";
        public string ValorInicial { get; set; } = "1";
        public ReactWindow? Janela { get; set; }

        private IList<Reference> _referenciasSelecionadas = new List<Reference>();

        public void Execute(UIApplication app)
        {
            if (Acao == "selecionar")
            {
                ExecutarSelecao(app);
            }
            else if (Acao == "processar")
            {
                ExecutarProcessamento(app);
            }
        }

        private void ExecutarSelecao(UIApplication app)
        {
            try
            {
                var uidoc = app.ActiveUIDocument;
                var filtro = new ElevationMarkerSelectionFilter();

                _referenciasSelecionadas = uidoc.Selection.PickObjects(
                    ObjectType.Element, filtro, "Selecione as elevações para renumerar");

                Janela?.EnviarMensagemParaReact(new
                {
                    tipo = "selecaoConcluida",
                    quantidade = _referenciasSelecionadas.Count
                });

                Janela?.Dispatcher.Invoke(() => Janela.TrazerParaFrente());
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                Janela?.EnviarMensagemParaReact(new { tipo = "selecaoCancelada" });
                Janela?.Dispatcher.Invoke(() => Janela.TrazerParaFrente());
            }
        }

        private void ExecutarProcessamento(UIApplication app)
        {
            var doc = app.ActiveUIDocument.Document;
            var vistaAtiva = app.ActiveUIDocument.ActiveView;
            var horizontais = new List<(ViewSection ViewSection, double CoordinateX, double CoordinateY)>();
            var verticais = new List<(ViewSection ViewSection, double CoordinateX, double CoordinateY)>();

            using var transaction = new Transaction(doc, "Renumeração de elevações");
            try
            {
                transaction.Start();

                foreach (var reference in _referenciasSelecionadas)
                {
                    if (doc.GetElement(reference) is not ElevationMarker elevationMarker)
                        continue;

                    var caixa = elevationMarker.get_BoundingBox(vistaAtiva);
                    var centro = (caixa.Min + caixa.Max) / 2;
                    var coordenadaX = Math.Round(centro.X, 1);
                    var coordenadaY = Math.Round(centro.Y, 1);

                    var indiceElevacao = -1;
                    ViewSection? viewSection = null;
                    for (int i = 0; i < 4; i++)
                    {
                        var viewSectionId = elevationMarker.GetViewId(i);
                        if (viewSectionId != null && viewSectionId != ElementId.InvalidElementId)
                        {
                            viewSection = doc.GetElement(viewSectionId) as ViewSection;
                            indiceElevacao = i;
                        }
                    }

                    if (viewSection == null)
                        continue;

                    if (indiceElevacao == 1 || indiceElevacao == 3)
                        horizontais.Add((viewSection, coordenadaX, coordenadaY));
                    else
                        verticais.Add((viewSection, coordenadaX, coordenadaY));
                }

                OrdenarPorPosicao(horizontais, ehHorizontal: true);
                OrdenarPorPosicao(verticais, ehHorizontal: false);
                var naOrdem = horizontais.Concat(verticais).Select(item => item.ViewSection).ToList();

                if (naOrdem.Count == 0)
                {
                    transaction.RollBack();
                    EnviarErro("Nenhuma elevação válida na seleção.");
                    return;
                }

                if (NomeFinalJaExiste(doc, naOrdem, out var nomeEmUso))
                {
                    transaction.RollBack();
                    EnviarErro($"O nome \"{nomeEmUso}\" já existe em outra vista fora da seleção. Troque o prefixo ou o número inicial.");
                    return;
                }

                // Passo 1 — nomes temporários únicos: liberam os nomes finais mesmo que a seleção já use algum deles
                // (evita o "nome em uso" quando as elevações já têm nomes como 1, 2, 3 — era o que travava a tela).
                var tempId = Guid.NewGuid().ToString("N").Substring(0, 8);
                for (int i = 0; i < naOrdem.Count; i++)
                    naOrdem[i].Name = $"__JFS_TMP_{tempId}_{i}";

                // Passo 2 — nomes finais, na ordem (horizontais e depois verticais).
                int valorAtual = int.Parse(ValorInicial);
                foreach (var viewSection in naOrdem)
                    viewSection.Name = $"{Prefixo}{valorAtual++}";

                transaction.Commit();

                Janela?.EnviarMensagemParaReact(new { tipo = "concluido", totalRenumerado = naOrdem.Count });
                Janela?.Dispatcher.Invoke(() => Janela.TrazerParaFrente());
            }
            catch (Exception e)
            {
                if (transaction.HasStarted())
                    transaction.RollBack();
                EnviarErro($"Erro ao renumerar: {e.Message}");
            }
        }

        /// <summary>Avisa a interface React de uma falha, para a tela sair do estado "Renumerando…".</summary>
        private void EnviarErro(string mensagem)
        {
            Janela?.EnviarMensagemParaReact(new { tipo = "erro", mensagem });
            Janela?.Dispatcher.Invoke(() => Janela.TrazerParaFrente());
        }

        /// <summary>True se algum nome final (prefixo + número) já pertence a uma vista fora da seleção (o Revit exige nome único).</summary>
        private bool NomeFinalJaExiste(Document doc, List<ViewSection> aRenumerar, out string nomeEmUso)
        {
            var daSelecao = new HashSet<ElementId>(aRenumerar.Select(viewSection => viewSection.Id));
            var nomesExistentes = new FilteredElementCollector(doc)
                .OfClass(typeof(View)).Cast<View>()
                .Where(vista => !daSelecao.Contains(vista.Id))
                .Select(vista => vista.Name)
                .ToHashSet();

            var valor = int.Parse(ValorInicial);
            foreach (var _ in aRenumerar)
            {
                var nome = $"{Prefixo}{valor++}";
                if (nomesExistentes.Contains(nome))
                {
                    nomeEmUso = nome;
                    return true;
                }
            }

            nomeEmUso = string.Empty;
            return false;
        }

        private void OrdenarPorPosicao(List<(ViewSection ViewSection, double CoordinateX, double CoordinateY)> elementos, bool ehHorizontal)
        {
            elementos.Sort((a, b) =>
            {
                if (ehHorizontal)
                {
                    int comparacaoY = b.CoordinateY.CompareTo(a.CoordinateY);
                    return comparacaoY != 0 ? comparacaoY : a.CoordinateX.CompareTo(b.CoordinateX);
                }
                else
                {
                    int comparacaoX = a.CoordinateX.CompareTo(b.CoordinateX);
                    return comparacaoX != 0 ? comparacaoX : a.CoordinateY.CompareTo(b.CoordinateY);
                }
            });
        }

        public string GetName()
        {
            return "Renumeração de elevações";
        }

        private class ElevationMarkerSelectionFilter : ISelectionFilter
        {
            public bool AllowElement(Element elem) => elem is ElevationMarker;
            public bool AllowReference(Reference reference, XYZ position) => true;
        }
    }
}