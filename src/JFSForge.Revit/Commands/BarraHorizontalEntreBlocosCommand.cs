using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using JFSForge.Revit.Application;
using JFSForge.Revit.Services;

namespace JFSForge.Revit.Commands
{
    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    public class BarraHorizontalEntreBlocosCommand : IExternalCommand
    {
        // ===== Correção de comprimento por lado (em cm, sobre a metade do comprimento) =====
        private const double CorrecaoLadoSemDobraCm = 0.5;    // soma
        private const double CorrecaoLadoComDobraCm = -4.5;   // subtrai

        // ===== Geometria =====
        private const double EspessuraDaFaixaCm = 1.0;
        private const double DeslocamentoVerticalCm = 1.0;   // mesma folga usada no Armador
        private const double DeslocamentoDetalhamentoCm = 50.0;
        private const double ToleranciaZCm = 0.5;

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            if (!ControleExpiracao.EstaValido())
            {
                TaskDialog.Show("JFS Forge - Versão Expirada", ControleExpiracao.ObterMensagemExpiracao());
                return Result.Failed;
            }

            try
            {
                var uidoc = commandData.Application.ActiveUIDocument;
                var doc = uidoc.Document;

                var grauteHorizontalSymbol = AcoHorizontalService.ObterGrauteHorizontalSymbol(doc);

                if (grauteHorizontalSymbol == null)
                {
                    TaskDialog.Show("Erro", "Familia de graute horizontal ausente no template");
                    return Result.Failed;
                }

                // ===== Seleções =====
                TaskDialog.Show("Barra Horizontal", "Selecione a parede onde a barra será criada.");
                var referenciaParede = uidoc.Selection.PickObject(
                    ObjectType.Element, new ElementSelectionFilter(e => e is Wall), "Selecione a parede");

                if (doc.GetElement(referenciaParede) is not Wall parede)
                    return Result.Cancelled;

                TaskDialog.Show("Barra Horizontal", "Selecione o bloco de uma das pontas da barra.");
                var referenciaEsquerda = uidoc.Selection.PickObject(
                    ObjectType.Element, new BlocoSelectionFilter(), "Selecione o bloco da esquerda");

                TaskDialog.Show("Barra Horizontal", "Selecione o bloco da outra ponta da barra.");
                var referenciaDireita = uidoc.Selection.PickObject(
                    ObjectType.Element, new BlocoSelectionFilter(), "Selecione o bloco da direita");

                if (doc.GetElement(referenciaEsquerda) is not FamilyInstance blocoEsquerda
                    || doc.GetElement(referenciaDireita) is not FamilyInstance blocoDireita)
                    return Result.Cancelled;

                if (blocoEsquerda.Id == blocoDireita.Id)
                {
                    TaskDialog.Show("Barra Horizontal", "Os dois blocos selecionados são o mesmo.");
                    return Result.Cancelled;
                }

                if (blocoEsquerda.Location is not LocationPoint pontoEsquerda
                    || blocoDireita.Location is not LocationPoint pontoDireita)
                {
                    TaskDialog.Show("Barra Horizontal", "Os blocos selecionados não têm ponto de localização.");
                    return Result.Failed;
                }

                TaskDialog.Show("Barra Horizontal", "Selecione um bloco de referência para o detalhamento.");
                var referenciaDetalhamento = uidoc.Selection.PickObject(
                    ObjectType.Element, new BlocoSelectionFilter(), "Selecione o bloco de referência para detalhamento");

                double cotaZDetalhamento = ((LocationPoint)doc.GetElement(referenciaDetalhamento).Location).Point.Z;

                // ===== Dobras =====
                var dialogoDobras = new TaskDialog("Barra Horizontal")
                {
                    MainInstruction = "Dobrar a barra nas pontas?",
                    MainContent = "Com dobras, o comando verifica se há parede perpendicular em cada ponta "
                                + "e aplica a dobra correspondente, como nas cintas de amarração.",
                    CommonButtons = TaskDialogCommonButtons.Cancel
                };
                dialogoDobras.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Com dobras");
                dialogoDobras.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, "Sem dobras");
                dialogoDobras.DefaultButton = TaskDialogResult.CommandLink1;

                var escolha = dialogoDobras.Show();

                if (escolha != TaskDialogResult.CommandLink1 && escolha != TaskDialogResult.CommandLink2)
                    return Result.Cancelled;

                bool comDobras = escolha == TaskDialogResult.CommandLink1;

                // ===== Geometria =====
                var curvaDaParede = ((LocationCurve)parede.Location).Curve;
                var direcaoParede = (curvaDaParede.GetEndPoint(1) - curvaDaParede.GetEndPoint(0)).Normalize();
                var vetorDirecaoExternaParede = parede.Orientation;

                double espessura = UnitUtils.ConvertToInternalUnits(EspessuraDaFaixaCm, UnitTypeId.Centimeters);
                double deslocamentoVertical = UnitUtils.ConvertToInternalUnits(DeslocamentoVerticalCm, UnitTypeId.Centimeters);
                double toleranciaZ = UnitUtils.ConvertToInternalUnits(ToleranciaZCm, UnitTypeId.Centimeters);
                double deslocamentoDetalhamento = UnitUtils.ConvertToInternalUnits(DeslocamentoDetalhamentoCm, UnitTypeId.Centimeters);

                double cotaZ = pontoEsquerda.Point.Z + deslocamentoVertical;
                var p0 = new XYZ(pontoEsquerda.Point.X, pontoEsquerda.Point.Y, cotaZ);
                var p1 = new XYZ(pontoDireita.Point.X, pontoDireita.Point.Y, cotaZ);

                var erros = new List<string>();
                int blocosEncontrados;
                int canaletasMarcadas = 0;

                using (var transacao = new Transaction(doc, "Barra horizontal entre blocos"))
                {
                    transacao.Start();

                    transacao.SetFailureHandlingOptions(
                        transacao.GetFailureHandlingOptions()
                         .SetDelayedMiniWarnings(true));

                    if (!grauteHorizontalSymbol.IsActive)
                    {
                        grauteHorizontalSymbol.Activate();
                        doc.Regenerate();
                    }

                    Solid faixa = AcoHorizontalService.CriarSolidoFaixa(p0, p1, espessura);

                    List<FamilyInstance> blocos;
                    double comprimento;

                    try
                    {
                        (blocos, comprimento) = AcoHorizontalService.ObterBlocosEComprimentoDaFaixa(doc, faixa, direcaoParede);
                    }
                    finally
                    {
                        faixa.Dispose();
                    }

                    blocosEncontrados = blocos.Count;

                    if (blocos.Count == 0)
                    {
                        transacao.RollBack();
                        TaskDialog.Show("Barra Horizontal", "Nenhum bloco encontrado entre os dois selecionados.");
                        return Result.Cancelled;
                    }

                    var pontoReferencia = new XYZ(p0.X, p0.Y, pontoEsquerda.Point.Z + deslocamentoVertical);
                    var posicao = AcoHorizontalService.ObterCentroDosBlocos(blocos, direcaoParede, pontoReferencia);

                    double rebaixo = AcoHorizontalService.ObterMenorRebaixo(blocos[0]);

                    FamilyInstance aco;

                    if (comDobras)
                    {
                        var paredesConectadas = AcoHorizontalService.GetWallsConnectedToWall(doc, parede);

                        aco = AcoHorizontalService.CriarAcoComDobras(
                            doc, grauteHorizontalSymbol, vetorDirecaoExternaParede, posicao, comprimento, paredesConectadas);
                    }
                    else
                    {
                        aco = AcoHorizontalService.CriarAcoSemDobras(
                            doc, grauteHorizontalSymbol, vetorDirecaoExternaParede, posicao, comprimento);
                    }

                    AplicarCorrecaoDeComprimento(aco, comprimento, erros);

                    AcoHorizontalService.SetarRebaixo(aco, rebaixo, erros, parede.Id);

                    AcoHorizontalService.DetalharAcos(
                        new List<(FamilyInstance fi, XYZ posicao)> { (aco, posicao) },
                        cotaZDetalhamento,
                        deslocamentoDetalhamento,
                        toleranciaZ);

                    canaletasMarcadas = AcoHorizontalService.MarcarCanaletas(blocos);

                    transacao.Commit();
                }

                var texto =
                    $"Barra criada.\n\n" +
                    $"Blocos cobertos: {blocosEncontrados}\n" +
                    $"Canaletas marcadas: {canaletasMarcadas}\n" +
                    $"Dobras: {(comDobras ? "sim" : "não")}";

                if (erros.Count > 0)
                    texto += "\n\nAvisos:\n" + string.Join("\n", erros);

                TaskDialog.Show("Barra Horizontal", texto);
                return Result.Succeeded;
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                return Result.Cancelled;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                TaskDialog.Show("JFS Forge - Erro", ex.Message);
                return Result.Failed;
            }
        }

        /// <summary>
        /// Reescreve COMPA/COMPB sobre a metade do comprimento, aplicando a correção
        /// de cada lado conforme ele tenha ou não dobra de 35. Roda depois da criação,
        /// sobrescrevendo o que o serviço já gravou.
        /// </summary>
        private void AplicarCorrecaoDeComprimento(FamilyInstance aco, double comprimento, List<string> erros)
        {
            Parameter compA = aco.LookupParameter("COMPA");
            Parameter compB = aco.LookupParameter("COMPB");

            if (compA == null || compB == null)
            {
                erros.Add($"Elemento {aco.Id}: COMPA/COMPB não encontrado no aço criado.");
                return;
            }

            double metade = comprimento / 2;

            double correcaoSemDobra = UnitUtils.ConvertToInternalUnits(CorrecaoLadoSemDobraCm, UnitTypeId.Centimeters);
            double correcaoComDobra = UnitUtils.ConvertToInternalUnits(CorrecaoLadoComDobraCm, UnitTypeId.Centimeters);

            compA.Set(metade + (TemDobra35(aco, "DOBRA_35_A", "DOBRA_35_AU") ? correcaoComDobra : correcaoSemDobra));
            compB.Set(metade + (TemDobra35(aco, "DOBRA_35_B", "DOBRA_35_BU") ? correcaoComDobra : correcaoSemDobra));
        }

        private bool TemDobra35(FamilyInstance aco, string nomeDobra, string nomeDobraUp)
        {
            return aco.LookupParameter(nomeDobra)?.AsInteger() == 1
                || aco.LookupParameter(nomeDobraUp)?.AsInteger() == 1;
        }
    }
}