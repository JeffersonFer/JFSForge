using Autodesk.Revit.DB;
using JFSForge.Core.Elevacoes;
using JFSForge.Revit.Services.ArmadorDeParedes;

namespace JFSForge.Revit.Services.Elevacoes
{
    /// <summary>
    /// Ajusta o crop de uma elevação para caber tudo o que está nas paredes do conjunto: pega a geometria de cada
    /// elemento como a vista a mostra, leva os pontos para o sistema da vista e enquadra com as margens. O recorte
    /// distante passa a ir até o fundo da parede mais funda, para nada sumir atrás dele.
    /// O que a geometria não traz — o detalhamento do aço horizontal, desenhado abaixo da parede (H_DETALHE), e linhas
    /// simbólicas de famílias — entra pelas cotas extras de cada elemento, dentro da largura dele.
    /// </summary>
    internal static class AjustadorDeCrop
    {
        private static readonly double FolgaDoFundo = Unidades.Cm(2);
        private static readonly double FundoMinimo = Unidades.Cm(5);

        /// <summary>Ajusta numa transação já aberta. Devolve quantos elementos entraram no enquadramento (0 = nada feito).</summary>
        public static int Ajustar(Document doc, ViewSection vista, IReadOnlyCollection<ElementId> elementos, MargensDoCrop margens)
        {
            var paraAVista = vista.CropBox.Transform.Inverse;
            var pontos = new List<XYZ>();
            var contados = 0;

            foreach (var id in elementos)
            {
                if (doc.GetElement(id) is not { } elemento)
                    continue;

                var doElemento = PontosDoElemento(elemento, vista);
                if (doElemento.Count == 0)
                    continue;

                contados++;
                doElemento.AddRange(EsticarNaVertical(doElemento, CotasAlemDaGeometria(elemento, vista), paraAVista));
                pontos.AddRange(doElemento.Select(paraAVista.OfPoint));
            }

            var retangulo = EnquadramentoDoCrop.Enquadrar(
                pontos.Select(ponto => (ponto.X, ponto.Y)),
                Unidades.Cm(margens.LateralCm), Unidades.Cm(margens.SuperiorCm), Unidades.Cm(margens.InferiorCm));
            if (retangulo is not { } r || r.Largura <= 0 || r.Altura <= 0)
                return 0;

            // O Z da caixa é o recorte (perto/longe) da vista: fica como está; o fundo vai pelo parâmetro.
            var atual = vista.CropBox;
            vista.CropBoxActive = true;
            vista.CropBox = new BoundingBoxXYZ
            {
                Transform = atual.Transform,
                Min = new XYZ(r.MinX, r.MinY, atual.Min.Z),
                Max = new XYZ(r.MaxX, r.MaxY, atual.Max.Z),
            };

            // O eixo Z da vista aponta para quem olha: o que está à frente tem Z negativo.
            var fundo = EnquadramentoDoCrop.ProfundidadeDistante(pontos.Select(ponto => -ponto.Z), FolgaDoFundo, FundoMinimo);
            if (vista.get_Parameter(BuiltInParameter.VIEWER_BOUND_OFFSET_FAR) is { IsReadOnly: false } recorteDistante)
                recorteDistante.Set(fundo);

            return contados;
        }

        /// <summary>Pontos da geometria do elemento como a vista o mostra; sem geometria nela, os cantos da caixa.</summary>
        private static List<XYZ> PontosDoElemento(Element elemento, View vista)
        {
            var pontos = new List<XYZ>();
            GeometryElement? geometria = null;
            try
            {
                geometria = elemento.get_Geometry(new Options { View = vista });
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException)
            {
                // Elementos que não dão geometria para a vista: ficam com a caixa.
            }

            if (geometria != null)
                Coletar(geometria, pontos);

            if (pontos.Count == 0 && elemento.get_BoundingBox(null) is { } caixa)
                pontos.AddRange(Cantos(caixa));

            return pontos;
        }

        /// <summary>
        /// Cotas do elemento que a geometria pode não trazer: a do detalhamento do aço horizontal e a altura da caixa do
        /// elemento nesta vista (famílias: inclui linhas simbólicas). Só a altura da caixa: a largura dela incha em
        /// paredes oblíquas.
        /// </summary>
        private static IEnumerable<double> CotasAlemDaGeometria(Element elemento, View vista)
        {
            if (elemento is not FamilyInstance instancia)
                yield break;

            if (ParametrosDoAco.CotaDoDetalhamento(instancia) is { } detalhe)
                yield return detalhe;

            if (instancia.get_BoundingBox(vista) is { } caixa)
            {
                var cotas = Cantos(caixa).Select(canto => canto.Z).ToList();
                yield return cotas.Min();
                yield return cotas.Max();
            }
        }

        /// <summary>Pontos nas cotas pedidas, nas duas pontas do elemento como a vista o vê (menor e maior X da vista).</summary>
        private static IEnumerable<XYZ> EsticarNaVertical(List<XYZ> pontos, IEnumerable<double> cotas, Transform paraAVista)
        {
            var lista = cotas.ToList();
            if (lista.Count == 0)
                yield break;

            var esquerda = pontos.MinBy(ponto => paraAVista.OfPoint(ponto).X)!;
            var direita = pontos.MaxBy(ponto => paraAVista.OfPoint(ponto).X)!;
            foreach (var cota in lista)
            {
                yield return new XYZ(esquerda.X, esquerda.Y, cota);
                yield return new XYZ(direita.X, direita.Y, cota);
            }
        }

        private static void Coletar(GeometryElement geometria, List<XYZ> pontos)
        {
            foreach (var objeto in geometria)
            {
                switch (objeto)
                {
                    case Solid solido when solido.Faces.Size > 0:
                        foreach (Edge aresta in solido.Edges)
                            pontos.AddRange(aresta.Tessellate());
                        break;
                    case Curve curva:
                        pontos.AddRange(curva.Tessellate());
                        break;
                    case Mesh malha:
                        pontos.AddRange(malha.Vertices);
                        break;
                    case PolyLine poligonal:
                        pontos.AddRange(poligonal.GetCoordinates());
                        break;
                    case Point ponto:
                        pontos.Add(ponto.Coord);
                        break;
                    case GeometryInstance instancia when instancia.GetInstanceGeometry() is { } interna:
                        Coletar(interna, pontos);
                        break;
                }
            }
        }

        private static IEnumerable<XYZ> Cantos(BoundingBoxXYZ caixa)
        {
            var (min, max) = (caixa.Min, caixa.Max);
            var transformacao = caixa.Transform ?? Transform.Identity;
            foreach (var x in new[] { min.X, max.X })
                foreach (var y in new[] { min.Y, max.Y })
                    foreach (var z in new[] { min.Z, max.Z })
                        yield return transformacao.OfPoint(new XYZ(x, y, z));
        }
    }
}
