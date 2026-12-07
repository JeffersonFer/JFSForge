using Autodesk.Revit.DB;
using JFSForge.Core.Elevacoes;

namespace JFSForge.Revit.Services.Elevacoes
{
    /// <summary>
    /// A crop de uma vista na folha, em pés de papel: largura, altura, do canto inferior esquerdo dela ao centro da vista
    /// (o ponto que o Revit posiciona) e o nível — do topo da crop até a cota 0 do modelo, para baixo; null se não se sabe.
    /// </summary>
    internal sealed record MedidaNaFolha(double Largura, double Altura, XYZ DoCantoAoCentro, double? Nivel)
    {
        /// <summary>Em cm, para a <see cref="MontagemDeFolhas"/>.</summary>
        public VistaAMontar ParaMontar(long id) =>
            new(id, Unidades.EmCm(Largura), Unidades.EmCm(Altura), Nivel is { } nivel ? Unidades.EmCm(nivel) : null);
    }

    /// <summary>
    /// As vistas na folha (viewports) das elevações: os tipos delas (que definem o título), pôr e mover entre folhas,
    /// medir a crop no papel e posicionar o título pela crop. Sem regra de montagem: isso é da <see cref="FolhasDeElevacoes"/>.
    /// </summary>
    internal static class VistasNaFolha
    {
        /// <summary>
        /// Os tipos de vista na folha (viewport) do projeto, pelo nome: os que têm o parâmetro de título de viewport, os
        /// parecidos com o padrão e os já usados em alguma folha (o Revit não tem uma classe própria para eles).
        /// </summary>
        public static List<ElementType> Tipos(Document doc)
        {
            var ids = new FilteredElementCollector(doc).OfClass(typeof(ElementType)).Cast<ElementType>()
                .Where(tipo => tipo.get_Parameter(BuiltInParameter.VIEWPORT_ATTR_SHOW_LABEL) != null)
                .Select(tipo => tipo.Id)
                .Concat(new FilteredElementCollector(doc).OfClass(typeof(Viewport)).Select(vista => vista.GetTypeId()))
                .ToHashSet();
            if (doc.GetElement(doc.GetDefaultElementTypeId(ElementTypeGroup.ViewportType)) is ElementType padrao)
                ids.UnionWith(padrao.GetSimilarTypes().Append(padrao.Id));
            return ids.Select(doc.GetElement).OfType<ElementType>()
                .OrderBy(tipo => tipo.Name, OrdemNatural.Comparador)
                .ToList();
        }

        /// <summary>O nome do tipo de vista na folha com a família de título que ele usa ("Tipo — título: Família: Tipo").</summary>
        public static string NomeDoTipo(ElementType tipo) =>
            tipo.get_Parameter(BuiltInParameter.VIEWPORT_ATTR_LABEL_TAG)?.AsElementId() is { } id
                && tipo.Document.GetElement(id) is FamilySymbol titulo
                ? $"{tipo.Name} — título: {titulo.FamilyName}: {titulo.Name}"
                : tipo.Name;

        /// <summary>
        /// Põe a vista na folha com o tipo de vista na folha pedido. O padrão do projeto vira esse tipo só durante a
        /// criação (o Revit usa o padrão ao criar) e volta depois; se mesmo assim vier outro, troca o tipo. A troca
        /// pode recriar o elemento com outro id: segue com o que ela devolve.
        /// </summary>
        public static Viewport Colocar(Document doc, ViewSheet folha, ElementId vista, ElementId? tipo)
        {
            var padrao = doc.GetDefaultElementTypeId(ElementTypeGroup.ViewportType);
            var trocarPadrao = tipo != null && tipo != padrao && doc.IsDefaultElementTypeIdValid(ElementTypeGroup.ViewportType, tipo);
            if (trocarPadrao)
                doc.SetDefaultElementTypeId(ElementTypeGroup.ViewportType, tipo!);
            Viewport colocada;
            try
            {
                colocada = Viewport.Create(doc, folha.Id, vista, XYZ.Zero);
            }
            finally
            {
                if (trocarPadrao)
                    doc.SetDefaultElementTypeId(ElementTypeGroup.ViewportType, padrao);
            }
            if (tipo == null || colocada.GetTypeId() == tipo)
                return colocada;
            var novo = colocada.ChangeTypeId(tipo);
            return novo != null && novo != ElementId.InvalidElementId && doc.GetElement(novo) is Viewport recriada
                ? recriada
                : (Viewport)doc.GetElement(colocada.Id);
        }

        /// <summary>
        /// Leva o centro do título de cada vista para o ponto da configuração (a partir do centro da crop, em % da meia
        /// crop). O deslocamento do título é em pés de papel; uma segunda volta acerta o que o Revit arredondar.
        /// </summary>
        public static void PosicionarTitulos(Document doc, IEnumerable<Viewport> vistas, ConfiguracaoDasFolhas configuracao)
        {
            var comTitulo = vistas.Where(vista => Titulo(vista) != null).ToList();
            for (var volta = 0; volta < 2; volta++)
            {
                var mudou = false;
                foreach (var vista in comTitulo)
                {
                    var (minimo, maximo, _) = Crop(doc, vista);
                    var (x, y) = configuracao.CentroDoTitulo(minimo.X, minimo.Y, maximo.X, maximo.Y);
                    var titulo = Titulo(vista)!;
                    var atual = (titulo.MinimumPoint + titulo.MaximumPoint) / 2;
                    var falta = new XYZ(x - atual.X, y - atual.Y, 0);
                    if (falta.GetLength() < Unidades.Cm(0.01))
                        continue;
                    vista.LabelOffset += falta;
                    mudou = true;
                }
                if (!mudou)
                    break;
                doc.Regenerate();
            }
        }

        /// <summary>O contorno do título no papel; null se a vista não mostra título.</summary>
        private static Outline? Titulo(Viewport vista)
        {
            try
            {
                return vista.GetLabelOutline() is { IsEmpty: false } titulo ? titulo : null;
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException)
            {
                return null;
            }
        }

        /// <summary>
        /// A crop da vista no papel (pés): os cantos da crop levados do modelo para a folha. Sem crop ativa, com crop
        /// partida ou se a conta não cair dentro da caixa da vista, a caixa da vista (que inclui níveis e anotações).
        /// ReferenciaY: onde a cota 0 do modelo cai no papel (Y da folha), para alinhar as vistas pelo nível; null se a
        /// vista não é vertical (o eixo Z do modelo não é o "para cima" dela) ou se a crop não foi lida.
        /// </summary>
        private static (XYZ Minimo, XYZ Maximo, double? ReferenciaY) Crop(Document doc, Viewport vista)
        {
            var caixa = vista.GetBoxOutline();
            var porCaixa = (caixa.MinimumPoint, caixa.MaximumPoint, (double?)null);
            try
            {
                if (doc.GetElement(vista.ViewId) is not View view || !view.CropBoxActive)
                    return porCaixa;
                var projecoes = view.GetModelToProjectionTransforms();
                if (projecoes.Count != 1)
                    return porCaixa;
                var paraFolha = vista.GetProjectionToSheetTransform().Multiply(projecoes[0].GetModelToProjectionTransform());
                var crop = view.CropBox;
                var cantos = new[] { (crop.Min.X, crop.Min.Y), (crop.Max.X, crop.Min.Y), (crop.Min.X, crop.Max.Y), (crop.Max.X, crop.Max.Y) }
                    .Select(canto => paraFolha.OfPoint(crop.Transform.OfPoint(new XYZ(canto.Item1, canto.Item2, crop.Max.Z))))
                    .ToList();
                var minimo = new XYZ(cantos.Min(ponto => ponto.X), cantos.Min(ponto => ponto.Y), 0);
                var maximo = new XYZ(cantos.Max(ponto => ponto.X), cantos.Max(ponto => ponto.Y), 0);
                var folga = Unidades.Cm(1);
                var dentro = minimo.X >= caixa.MinimumPoint.X - folga && minimo.Y >= caixa.MinimumPoint.Y - folga
                    && maximo.X <= caixa.MaximumPoint.X + folga && maximo.Y <= caixa.MaximumPoint.Y + folga
                    && maximo.X - minimo.X > folga / 10 && maximo.Y - minimo.Y > folga / 10;
                if (!dentro)
                    return porCaixa;
                double? referenciaY = null;
                if (Math.Abs(view.UpDirection.Z - 1) < 1e-6)
                {
                    var centro = crop.Transform.OfPoint((crop.Min + crop.Max) / 2);
                    referenciaY = paraFolha.OfPoint(new XYZ(centro.X, centro.Y, 0)).Y;
                }
                return (minimo, maximo, referenciaY);
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException)
            {
                return porCaixa;
            }
        }

        /// <summary>A crop da vista medida no papel (ver <see cref="MedidaNaFolha"/>). O título não conta: com espaço 0 as crops encostam.</summary>
        public static MedidaNaFolha Medir(Viewport vista)
        {
            var (minimo, maximo, referenciaY) = Crop(vista.Document, vista);
            var caixa = vista.GetBoxOutline();
            var centro = (caixa.MinimumPoint + caixa.MaximumPoint) / 2;
            return new MedidaNaFolha(maximo.X - minimo.X, maximo.Y - minimo.Y, new XYZ(centro.X - minimo.X, centro.Y - minimo.Y, 0), maximo.Y - referenciaY);
        }

        /// <summary>Passa a vista para outra folha (apaga e põe de novo), com o mesmo tipo e o título no mesmo lugar em relação a ela.</summary>
        public static Viewport Mover(Document doc, Viewport vista, ViewSheet folha, ElementId? tipo)
        {
            var (viewId, deslocamentoDoTitulo) = (vista.ViewId, vista.LabelOffset);
            doc.Delete(vista.Id);
            var movida = Colocar(doc, folha, viewId, tipo);
            movida.LabelOffset = deslocamentoDoTitulo;
            return movida;
        }

    }
}
