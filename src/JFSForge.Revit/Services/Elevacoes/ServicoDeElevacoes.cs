using Autodesk.Revit.DB;
using JFSForge.Core.Elevacoes;

namespace JFSForge.Revit.Services.Elevacoes
{
    /// <summary>Situação de um conjunto no modelo: o que ainda existe dele.</summary>
    internal enum SituacaoDoConjunto { Ok, SemElevacao, ElevacaoExcluida, ParedeExcluida, ReferenciaExcluida }

    /// <summary>Resultado de ajustar o crop de uma elevação.</summary>
    internal sealed record AjusteFeito(string Elevacao, int Elementos, string? Problema);

    /// <summary>Operações sobre os conjuntos de elevação no modelo: achar paredes e vistas, inferir vínculos, ajustar crops.</summary>
    internal static class ServicoDeElevacoes
    {
        /// <summary>Distância além do recorte distante em que ainda se procura a parede de uma elevação sem vínculo.</summary>

        public static List<Wall> Paredes(Document doc, ConjuntoDeElevacao conjunto) =>
            conjunto.Paredes
                .Select(id => doc.GetElement(new ElementId(id)) as Wall)
                .OfType<Wall>()
                .ToList();

        public static ViewSection? Vista(Document doc, ConjuntoDeElevacao conjunto) =>
            conjunto.Elevacao is { } id ? doc.GetElement(new ElementId(id)) as ViewSection : null;

        public static SituacaoDoConjunto Situacao(Document doc, ConjuntoDeElevacao conjunto)
        {
            if (doc.GetElement(new ElementId(conjunto.ParedeDeReferencia)) is not Wall)
                return SituacaoDoConjunto.ReferenciaExcluida;
            if (conjunto.Paredes.Any(id => doc.GetElement(new ElementId(id)) is not Wall))
                return SituacaoDoConjunto.ParedeExcluida;
            if (conjunto.Elevacao == null)
                return SituacaoDoConjunto.SemElevacao;
            return Vista(doc, conjunto) == null ? SituacaoDoConjunto.ElevacaoExcluida : SituacaoDoConjunto.Ok;
        }

        /// <summary>Elevações a partir do que foi selecionado: vistas de elevação (no navegador) ou marcadores.</summary>
        public static List<ViewSection> ElevacoesDe(Document doc, IEnumerable<ElementId> ids)
        {
            var vistas = new List<ViewSection>();
            foreach (var id in ids)
            {
                switch (doc.GetElement(id))
                {
                    case ViewSection { ViewType: ViewType.Elevation, IsTemplate: false } vista:
                        vistas.Add(vista);
                        break;
                    case ElevationMarker marcador:
                        vistas.AddRange(VistasDoMarcador(doc, marcador));
                        break;
                }
            }

            return vistas.GroupBy(vista => vista.Id).Select(grupo => grupo.First()).ToList();
        }

        public static IEnumerable<ViewSection> VistasDoMarcador(Document doc, ElevationMarker marcador)
        {
            for (var indice = 0; indice < marcador.MaximumViewCount; indice++)
            {
                var id = marcador.GetViewId(indice);
                if (id != ElementId.InvalidElementId && doc.GetElement(id) is ViewSection vista)
                    yield return vista;
            }
        }

        /// <summary>Recorte distante máximo de uma elevação "de parede" (as do plugin ficam na espessura da parede).</summary>
        private static readonly double FundoDeElevacaoDeParede = Unidades.Cm(100);

        /// <summary>
        /// Elevações do projeto sem conjunto que parecem ser de parede (recorte distante raso). As elevações gerais do
        /// edifício (Norte, Sul...) ficam de fora para não serem ligadas a uma parede qualquer.
        /// </summary>
        public static List<ViewSection> ElevacoesSemVinculo(Document doc, DadosDasElevacoes dados) =>
            new FilteredElementCollector(doc)
                .OfClass(typeof(ViewSection))
                .Cast<ViewSection>()
                .Where(vista => !vista.IsTemplate && vista.ViewType == ViewType.Elevation)
                .Where(vista => dados.ConjuntoDaElevacao(vista.Id.Value) == null)
                .Where(vista =>
                    vista.get_Parameter(BuiltInParameter.VIEWER_BOUND_OFFSET_FAR) is { } fundo
                    && fundo.AsDouble() <= FundoDeElevacaoDeParede)
                .ToList();

        /// <summary>
        /// A parede que uma elevação sem vínculo mostra (critério em <see cref="InferenciaDeParede"/>): reta, paralela ao
        /// plano da vista e aparecendo no recorte; ganha a que cabe mais inteira no crop e no recorte distante — a da
        /// elevação do plugin cabe toda e a paralela logo atrás fica de fora —, depois a da frente, depois a de face
        /// interna voltada para a vista. Null se nenhuma aparece.
        /// </summary>
        public static Wall? ParedeInferida(Document doc, ViewSection vista)
        {
            var caixa = vista.CropBox;
            var paraAVista = caixa.Transform.Inverse;
            var direcao = vista.ViewDirection;
            var recorte = new RecorteDaVista(
                Unidades.EmCm(caixa.Min.X), Unidades.EmCm(caixa.Max.X), Unidades.EmCm(caixa.Min.Y), Unidades.EmCm(caixa.Max.Y),
                Unidades.EmCm(vista.get_Parameter(BuiltInParameter.VIEWER_BOUND_OFFSET_FAR)?.AsDouble() ?? 0));

            var paredes = new FilteredElementCollector(doc)
                .OfClass(typeof(Wall))
                .Cast<Wall>()
                .Where(parede => parede.Location is LocationCurve { Curve: Line })
                .Where(parede => Math.Abs(parede.Orientation.Normalize().DotProduct(direcao)) > 0.999)
                .ToDictionary(parede => parede.Id.Value);

            var candidatas = paredes.Values.Select(parede =>
            {
                var linha = (Line)((LocationCurve)parede.Location).Curve;
                var inicio = paraAVista.OfPoint(linha.GetEndPoint(0));
                var fim = paraAVista.OfPoint(linha.GetEndPoint(1));
                var meio = linha.Evaluate(0.5, true);
                var caixaDaParede = parede.get_BoundingBox(null);
                var baixo = paraAVista.OfPoint(new XYZ(meio.X, meio.Y, caixaDaParede?.Min.Z ?? meio.Z)).Y;
                var alto = paraAVista.OfPoint(new XYZ(meio.X, meio.Y, caixaDaParede?.Max.Z ?? meio.Z)).Y;
                return new CandidataAParede(
                    parede.Id.Value,
                    Unidades.EmCm(Math.Min(inicio.X, fim.X)), Unidades.EmCm(Math.Max(inicio.X, fim.X)),
                    Unidades.EmCm(baixo), Unidades.EmCm(alto),
                    Unidades.EmCm(-paraAVista.OfPoint(meio).Z),
                    Unidades.EmCm(parede.Width),
                    parede.Orientation.DotProduct(direcao) < 0);
            });

            return InferenciaDeParede.Escolher(recorte, candidatas) is { } id ? paredes[id] : null;
        }

        /// <summary>
        /// Vincula elevações sem conjunto à parede que mostram (cria conjuntos de uma parede). Paredes que já estão em
        /// outro conjunto não são tiradas de lá. Devolve quantas foram vinculadas.
        /// </summary>
        public static int VincularPorInferencia(Document doc, DadosDasElevacoes dados, IEnumerable<ViewSection> vistas, List<string> naoVinculadas)
        {
            var vinculadas = 0;
            foreach (var vista in vistas)
            {
                if (dados.ConjuntoDaElevacao(vista.Id.Value) != null)
                    continue;

                var parede = ParedeInferida(doc, vista);
                if (parede == null)
                {
                    naoVinculadas.Add($"{vista.Name}: nenhuma parede paralela à frente dela");
                    continue;
                }

                var existente = dados.ConjuntoDaParede(parede.Id.Value);
                if (existente != null)
                {
                    if (existente.Elevacao != null && Vista(doc, existente) != null)
                    {
                        naoVinculadas.Add($"{vista.Name}: a parede {parede.Id.Value} já está na elevação {Vista(doc, existente)!.Name}");
                        continue;
                    }

                    dados.Vincular(existente, vista.Id.Value);
                }
                else
                {
                    dados.Criar(parede.Id.Value, Array.Empty<long>(), vista.Id.Value);
                }

                vinculadas++;
            }

            return vinculadas;
        }

        /// <summary>Ajusta o crop da elevação do conjunto (transação aberta).</summary>
        public static AjusteFeito AjustarCrop(Document doc, DadosDasElevacoes dados, ConjuntoDeElevacao conjunto)
        {
            var vista = Vista(doc, conjunto);
            if (vista == null)
                return new AjusteFeito("—", 0, "o conjunto não tem elevação");

            var paredes = Paredes(doc, conjunto);
            if (paredes.Count == 0)
                return new AjusteFeito(vista.Name, 0, "as paredes do conjunto foram excluídas");

            var elementos = ElementosDaElevacao.Das(doc, paredes);
            var contados = AjustadorDeCrop.Ajustar(doc, vista, elementos, dados.Margens);
            return new AjusteFeito(vista.Name, contados, contados == 0 ? "nenhum elemento com geometria na vista" : null);
        }

        /// <summary>
        /// Ajusta o crop de elevações avulsas (transação aberta): as sem vínculo são ligadas antes à parede que mostram.
        /// Devolve as ajustadas, quantas foram vinculadas e os problemas.
        /// </summary>
        public static (List<string> Ajustadas, int Vinculadas, List<string> Problemas) AjustarElevacoes(
            Document doc, DadosDasElevacoes dados, IReadOnlyCollection<ViewSection> vistas)
        {
            var problemas = new List<string>();
            var vinculadas = VincularPorInferencia(doc, dados, vistas, problemas);
            var ajustadas = new List<string>();

            foreach (var vista in vistas)
            {
                if (dados.ConjuntoDaElevacao(vista.Id.Value) is not { } conjunto)
                    continue; // já está nos problemas: não deu para achar a parede

                var ajuste = AjustarCrop(doc, dados, conjunto);
                if (ajuste.Problema != null)
                    problemas.Add($"{ajuste.Elevacao}: {ajuste.Problema}");
                else
                    ajustadas.Add($"{ajuste.Elevacao} ({ajuste.Elementos} elementos)");
            }

            return (ajustadas, vinculadas, problemas);
        }

        /// <summary>
        /// A elevação, se ela não tem parede: sem vínculo, ou de um conjunto cuja parede de referência foi apagada. Null se
        /// ela não existe ou se já mostra uma parede.
        /// </summary>
        public static ViewSection? ElevacaoSemParede(Document doc, DadosDasElevacoes dados, long elevacao) =>
            doc.GetElement(new ElementId(elevacao)) is ViewSection vista
            && (dados.ConjuntoDaElevacao(elevacao) is not { } conjunto || doc.GetElement(new ElementId(conjunto.ParedeDeReferencia)) is not Wall)
                ? vista
                : null;

        /// <summary>Apaga a vista de elevação e, se ficar vazio, o marcador dela (transação aberta).</summary>
        public static void ApagarElevacao(Document doc, ViewSection vista)
        {
            var marcador = new FilteredElementCollector(doc)
                .OfClass(typeof(ElevationMarker))
                .Cast<ElevationMarker>()
                .FirstOrDefault(candidato => VistasDoMarcador(doc, candidato).Any(outra => outra.Id == vista.Id));

            doc.Delete(vista.Id);
            if (marcador != null && doc.GetElement(marcador.Id) is ElevationMarker restante && !restante.HasElevations())
                doc.Delete(restante.Id);
        }

        /// <summary>Esconde o contorno do crop de todas as elevações com crop ativo (transação aberta). Devolve quantas.</summary>
        public static int OcultarCrops(Document doc)
        {
            var vistas = new FilteredElementCollector(doc)
                .OfClass(typeof(View))
                .Cast<View>()
                .Where(vista => !vista.IsTemplate && vista.ViewType == ViewType.Elevation && vista.CropBoxActive && vista.CropBoxVisible)
                .ToList();

            foreach (var vista in vistas)
                vista.CropBoxVisible = false;
            return vistas.Count;
        }

        /// <summary>Cria a elevação do conjunto e ajusta o crop dela (transação aberta).</summary>
        public static ViewSection CriarElevacao(Document doc, DadosDasElevacoes dados, ConjuntoDeElevacao conjunto, ViewFamilyType tipo, View planta)
        {
            var paredes = Paredes(doc, conjunto);
            var referencia = paredes.FirstOrDefault(parede => parede.Id.Value == conjunto.ParedeDeReferencia)
                ?? throw new InvalidOperationException("A parede de referência foi excluída.");

            var vista = CriadorDeElevacao.Criar(doc, tipo, planta, referencia, paredes);
            dados.Vincular(conjunto, vista.Id.Value);

            // O crop só pode ser lido certo depois que o marcador girou e a vista existe de fato.
            doc.Regenerate();
            AjustadorDeCrop.Ajustar(doc, vista, ElementosDaElevacao.Das(doc, paredes), dados.Margens);
            return vista;
        }
    }
}
