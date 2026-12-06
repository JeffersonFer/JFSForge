using System.Text.Json.Serialization;
using Autodesk.Revit.DB;

namespace JFSForge.Revit.Services.ArmadorDeParedes
{
    /// <summary>Parede como a janela recebe (cm, posição no perímetro, aberturas).</summary>
    internal sealed record ParedeDescrita(
        [property: JsonPropertyName("id")] long Id,
        [property: JsonPropertyName("nome")] string Nome,
        [property: JsonPropertyName("nivel")] string Nivel,
        [property: JsonPropertyName("alturaCm")] double AlturaCm,
        [property: JsonPropertyName("portas")] int Portas,
        [property: JsonPropertyName("janelas")] int Janelas,
        [property: JsonPropertyName("posicao")] string Posicao);

    /// <summary>
    /// Lê as paredes do Armador para a janela: quais entram (comentário de tipo), altura, nível, portas/janelas e a
    /// posição no perímetro do pavimento.
    /// </summary>
    internal static class DescritorDeParedes
    {
        public static bool TemComentario(Wall parede, string comentario)
        {
            var valor = parede.WallType?.get_Parameter(BuiltInParameter.ALL_MODEL_TYPE_COMMENTS)?.AsString();
            return string.Equals(valor?.Trim(), comentario.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Todas as paredes do modelo com o comentário de tipo.</summary>
        public static List<Wall> ParedesDoModelo(Document doc, string comentario) =>
            new FilteredElementCollector(doc)
                .OfClass(typeof(Wall))
                .Cast<Wall>()
                .Where(parede => TemComentario(parede, comentario))
                .ToList();

        public static List<ParedeDescrita> Descrever(Document doc, IReadOnlyList<Wall> paredes, string comentario, BaseDoPerimetro baseDoPerimetro)
        {
            if (paredes.Count == 0)
                return new List<ParedeDescrita>();

            var posicoes = ClassificadorDePerimetro.Classificar(doc, paredes, parede => TemComentario(parede, comentario), baseDoPerimetro);
            var portasPorParede = ContarHospedados(doc, BuiltInCategory.OST_Doors);
            var janelasPorParede = ContarHospedados(doc, BuiltInCategory.OST_Windows);

            return paredes.Select(parede => new ParedeDescrita(
                Id: parede.Id.Value,
                Nome: $"{parede.WallType.Name} · {parede.Id.Value}",
                Nivel: (doc.GetElement(parede.LevelId) as Level)?.Name ?? "",
                AlturaCm: Math.Round(ArmadorDeParedesMotor.AlturaDaParedeCm(parede), 1),
                Portas: portasPorParede.TryGetValue(parede.Id, out var portas) ? portas : 0,
                Janelas: janelasPorParede.TryGetValue(parede.Id, out var janelas) ? janelas : 0,
                Posicao: (posicoes.TryGetValue(parede.Id, out var posicao) ? posicao : PosicaoDaParede.Indefinida) switch
                {
                    PosicaoDaParede.Externa => "externa",
                    PosicaoDaParede.Interna => "interna",
                    _ => "indefinida",
                })).ToList();
        }

        private static Dictionary<ElementId, int> ContarHospedados(Document doc, BuiltInCategory categoria) =>
            new FilteredElementCollector(doc)
                .OfCategory(categoria)
                .WhereElementIsNotElementType()
                .OfType<FamilyInstance>()
                .Where(instancia => instancia.Host != null)
                .GroupBy(instancia => instancia.Host.Id)
                .ToDictionary(grupo => grupo.Key, grupo => grupo.Count());
    }
}
