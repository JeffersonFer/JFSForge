using System.Globalization;
using Autodesk.Revit.DB;
using JFSForge.Core.Niveis;

namespace JFSForge.Revit.Services.Niveis
{
    /// <summary>
    /// Cota de nível (spot elevation) num representante de cada nível da vista: o maior piso e a maior viga de cada
    /// cota, na face de topo. Cotar a mesma vista de novo apaga as cotas que a ferramenta pôs lá antes.
    /// </summary>
    internal static class CotasDeNiveis
    {
        /// <summary>Afastamento da dobra e da ponta da cota, em mm de papel.</summary>
        private const double AfastamentoMm = 5;

        private static readonly HashSet<ViewType> VistasAceitas = new()
        {
            ViewType.FloorPlan, ViewType.CeilingPlan, ViewType.EngineeringPlan, ViewType.AreaPlan,
        };

        public static bool Aceita(View? vista) => vista is { IsTemplate: false } && VistasAceitas.Contains(vista.ViewType);

        /// <summary>Cota a vista (transação aberta). Devolve quantas cotas criou e os problemas.</summary>
        public static (int Criadas, List<string> Problemas) Cotar(Document doc, View vista, DadosDeNiveis dados)
        {
            var config = dados.Configuracao;
            var problemas = new List<string>();
            var chave = vista.Id.Value.ToString(CultureInfo.InvariantCulture);

            if (dados.CotasPorVista.TryGetValue(chave, out var anteriores))
            {
                var ainda = anteriores.Select(id => new ElementId(id)).Where(id => doc.GetElement(id) != null).ToList();
                if (ainda.Count > 0)
                    doc.Delete(ainda);
            }

            var tipoDosPisos = Tipo(doc, config.TipoDeCotaDosPisos);
            var tipoDasVigas = Tipo(doc, config.TipoDeCotaDasVigas) ?? tipoDosPisos;
            var criadas = new List<long>();

            foreach (var nivel in LeitorDeNiveis.LerNaVista(doc, config, vista))
            {
                foreach (var (categoria, tipo) in new[] { (CategoriaDoNivel.Piso, tipoDosPisos), (CategoriaDoNivel.Viga, tipoDasVigas) })
                {
                    var representante = nivel.Representante(categoria);
                    if (representante == null)
                        continue;

                    var rotulo = $"{(categoria == CategoriaDoNivel.Piso ? "piso" : "viga")} {nivel.Rotulo}";
                    var (id, aviso) = Criar(doc, vista, doc.GetElement(new ElementId(representante.Id)), tipo);
                    if (id is long criada)
                        criadas.Add(criada);
                    if (aviso != null)
                        problemas.Add(id == null ? $"{rotulo} (id {representante.Id}): {aviso}" : $"{rotulo}: {aviso}");
                }
            }

            dados.CotasPorVista[chave] = criadas;
            return (criadas.Count, problemas);
        }

        /// <summary>Cria a cota e põe o tipo escolhido. Id null = não criou; o aviso explica o que faltou.</summary>
        private static (long? Id, string? Aviso) Criar(Document doc, View vista, Element? elemento, ElementId? tipo)
        {
            if (elemento == null)
                return (null, "elemento não encontrado");

            if (FaceDeTopo(elemento, vista) is not { } topo)
                return (null, "sem face de topo horizontal visível na vista");
            var (referencia, ponto) = topo;

            var afastamento = Unidades.Mm(AfastamentoMm) * vista.Scale;
            var dobra = ponto + new XYZ(afastamento, afastamento, 0);
            var fim = dobra + new XYZ(afastamento, 0, 0);

            ElementId id;
            try
            {
                var cota = doc.Create.NewSpotElevation(vista, referencia, ponto, dobra, fim, ponto, false);
                if (cota == null)
                    return (null, "o Revit não criou a cota");
                id = cota.Id;
                if (tipo == null || cota.GetTypeId() == tipo)
                    return (id.Value, null);
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException erro)
            {
                return (null, erro.Message);
            }

            // Trocar o tipo pode fazer o Revit substituir a cota por outra: o objeto antigo deixa de valer, então
            // tudo daqui em diante é pelo id (e, se ela foi trocada, pelo id novo).
            try
            {
                var devolvido = ((SpotDimension)doc.GetElement(id)).ChangeTypeId(tipo);
                if (doc.GetElement(id) is SpotDimension)
                    return (id.Value, null);
                if (devolvido != null && doc.GetElement(devolvido) is SpotDimension substituta)
                    return (substituta.Id.Value, null);
                return (null, "a cota sumiu ao trocar o tipo");
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException erro)
            {
                var aviso = $"cota criada com o tipo padrão (não aceitou o tipo escolhido: {erro.Message})";
                return (doc.GetElement(id) is SpotDimension ? id.Value : null, aviso);
            }
        }

        /// <summary>A face plana virada para cima mais alta do elemento e um ponto dentro dela (centro do maior triângulo).</summary>
        private static (Reference Referencia, XYZ Ponto)? FaceDeTopo(Element elemento, View vista)
        {
            var geometria = elemento.get_Geometry(new Options { ComputeReferences = true, View = vista });
            if (geometria == null)
                return null;

            PlanarFace? melhor = null;
            foreach (var face in Faces(geometria))
            {
                if (face is not PlanarFace plana || plana.FaceNormal.Z < 0.99 || plana.Reference == null)
                    continue;
                if (melhor == null || plana.Origin.Z > melhor.Origin.Z + 1e-6
                    || (Math.Abs(plana.Origin.Z - melhor.Origin.Z) <= 1e-6 && plana.Area > melhor.Area))
                    melhor = plana;
            }

            if (melhor == null)
                return null;

            var malha = melhor.Triangulate();
            XYZ? centro = null;
            var maiorArea = -1.0;
            for (var i = 0; i < malha.NumTriangles; i++)
            {
                var triangulo = malha.get_Triangle(i);
                XYZ a = triangulo.get_Vertex(0), b = triangulo.get_Vertex(1), c = triangulo.get_Vertex(2);
                var area = (b - a).CrossProduct(c - a).GetLength();
                if (area > maiorArea)
                {
                    maiorArea = area;
                    centro = (a + b + c) / 3;
                }
            }

            return centro == null ? null : (melhor.Reference, centro);
        }

        private static IEnumerable<Face> Faces(GeometryElement geometria)
        {
            foreach (var objeto in geometria)
            {
                if (objeto is Solid solido && solido.Faces.Size > 0)
                {
                    foreach (Face face in solido.Faces)
                        yield return face;
                }
                else if (objeto is GeometryInstance instancia)
                {
                    foreach (var face in Faces(instancia.GetInstanceGeometry()))
                        yield return face;
                }
            }
        }

        /// <summary>O tipo de cota de nível guardado, se ainda existe; senão o padrão do projeto.</summary>
        private static ElementId? Tipo(Document doc, long? id)
        {
            if (id is long valor && doc.GetElement(new ElementId(valor)) is SpotDimensionType { StyleType: DimensionStyleType.SpotElevation } tipo)
                return tipo.Id;
            var padrao = doc.GetDefaultElementTypeId(ElementTypeGroup.SpotElevationType);
            return padrao == ElementId.InvalidElementId ? null : padrao;
        }

        /// <summary>Tipos de cota de nível do projeto, para a janela.</summary>
        public static List<(long Id, string Nome)> Tipos(Document doc) =>
            new FilteredElementCollector(doc)
                .OfClass(typeof(SpotDimensionType))
                .Cast<SpotDimensionType>()
                .Where(tipo => tipo.StyleType == DimensionStyleType.SpotElevation)
                .Select(tipo => (tipo.Id.Value, Nome: $"{tipo.FamilyName}: {tipo.Name}"))
                .OrderBy(tipo => tipo.Nome)
                .ToList();
    }
}
