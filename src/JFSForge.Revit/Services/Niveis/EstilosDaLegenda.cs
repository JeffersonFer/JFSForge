using Autodesk.Revit.DB;
using JFSForge.Core.Niveis;

namespace JFSForge.Revit.Services.Niveis
{
    /// <summary>
    /// Tipos e estilos que a legenda usa: tipos de texto, estilos de linha do contorno e os tipos de região "JFS Nível …"
    /// (um por nível, com todas as propriedades definidas aqui: nada é herdado do tipo copiado).
    /// </summary>
    internal static class EstilosDaLegenda
    {
        private const int PesoDaLinhaDoTipo = 1;
        private const double AlturaPadraoDoTextoMm = 2.5;

        // ===================== Textos =====================

        /// <summary>Tipos de texto do projeto, para a janela.</summary>
        public static List<(long Id, string Nome)> TiposDeTexto(Document doc) =>
            new FilteredElementCollector(doc)
                .OfClass(typeof(TextNoteType))
                .Cast<TextNoteType>()
                .Select(tipo => (tipo.Id.Value, tipo.Name))
                .OrderBy(tipo => tipo.Name)
                .ToList();

        /// <summary>O tipo de texto escolhido, se ainda existe; senão o padrão do projeto.</summary>
        public static ElementId TipoDeTexto(Document doc, long? id) =>
            id is long valor && doc.GetElement(new ElementId(valor)) is TextNoteType tipo
                ? tipo.Id
                : doc.GetDefaultElementTypeId(ElementTypeGroup.TextNoteType);

        /// <summary>Altura das letras do tipo de texto, em mm de papel.</summary>
        public static double AlturaEmMm(Document doc, ElementId tipoDeTexto) =>
            doc.GetElement(tipoDeTexto)?.get_Parameter(BuiltInParameter.TEXT_SIZE)?.AsDouble() is double pes
                ? Unidades.EmMm(pes)
                : AlturaPadraoDoTextoMm;

        // ===================== Contorno =====================

        /// <summary>Estilos de linha aceitos no contorno de região preenchida, para a janela.</summary>
        public static List<(long Id, string Nome)> LinhasDaBorda(Document doc) =>
            EstilosAceitos(doc)
                .Select(estilo => (estilo.Id.Value, estilo.Name))
                .OrderBy(estilo => estilo.Name)
                .ToList();

        /// <summary>
        /// O contorno padrão: linhas médias (pela categoria; pelo nome, se o projeto as tiver renomeado); null = o
        /// padrão do Revit.
        /// </summary>
        public static ElementId? LinhaPadrao(Document doc)
        {
            var estilos = EstilosAceitos(doc);
            var medias = new ElementId(BuiltInCategory.OST_CurvesMediumLines);
            return estilos.FirstOrDefault(estilo => estilo.GraphicsStyleCategory?.Id == medias)?.Id
                   ?? estilos.FirstOrDefault(estilo => estilo.Name.Contains("médias", StringComparison.CurrentCultureIgnoreCase)
                                                       || estilo.Name.Contains("medium", StringComparison.OrdinalIgnoreCase))?.Id;
        }

        /// <summary>O contorno das formas coloridas: o escolhido, se a região aceitar; senão o padrão.</summary>
        public static ElementId? Borda(Document doc, long? escolhido) =>
            EstilosAceitos(doc).FirstOrDefault(estilo => estilo.Id.Value == escolhido)?.Id ?? LinhaPadrao(doc);

        /// <summary>
        /// O contorno da forma vazia ("não colorir"), que precisa aparecer: o escolhido se não for invisível; senão o
        /// padrão; senão o primeiro visível.
        /// </summary>
        public static ElementId? BordaVisivel(Document doc, long? escolhido)
        {
            var invisiveis = new ElementId(BuiltInCategory.OST_InvisibleLines);
            var visiveis = EstilosAceitos(doc).Where(estilo => estilo.GraphicsStyleCategory?.Id != invisiveis).ToList();
            var padrao = LinhaPadrao(doc);
            return visiveis.FirstOrDefault(estilo => estilo.Id.Value == escolhido)?.Id
                   ?? visiveis.FirstOrDefault(estilo => estilo.Id == padrao)?.Id
                   ?? visiveis.FirstOrDefault()?.Id;
        }

        private static List<GraphicsStyle> EstilosAceitos(Document doc) =>
            FilledRegion.GetValidLineStyleIdsForFilledRegion(doc)
                .Select(id => doc.GetElement(id))
                .OfType<GraphicsStyle>()
                .ToList();

        // ===================== Tipos de região =====================

        /// <summary>
        /// O tipo de região do nível (criado ou atualizado): frente sólida na cor, ou sem padrão se <paramref name="cor"/>
        /// é null (forma vazia, só o contorno aparece); sem fundo, sem máscara, linha fina.
        /// </summary>
        public static ElementId TipoDeRegiao(Document doc, string nome, Color? cor, ElementId solido)
        {
            var tipos = new FilteredElementCollector(doc).OfClass(typeof(FilledRegionType)).Cast<FilledRegionType>().ToList();
            var tipo = tipos.FirstOrDefault(existente => existente.Name == nome)
                       ?? (FilledRegionType)(tipos.FirstOrDefault()
                           ?? throw new InvalidOperationException("O projeto não tem nenhum tipo de região preenchida para copiar.")).Duplicate(nome);

            if (cor != null)
            {
                if (solido != ElementId.InvalidElementId)
                    tipo.ForegroundPatternId = solido;
                tipo.ForegroundPatternColor = cor;
            }
            else if (!Tentar(() => tipo.ForegroundPatternId = ElementId.InvalidElementId))
            {
                tipo.ForegroundPatternColor = new Color(255, 255, 255); // não aceitou "nenhum": branco no lugar
            }

            Tentar(() => tipo.BackgroundPatternId = ElementId.InvalidElementId);
            Tentar(() => tipo.IsMasking = false);
            Tentar(() => tipo.LineWeight = PesoDaLinhaDoTipo);
            return tipo.Id;
        }

        /// <summary>Apaga os tipos "JFS Nível …" de níveis que não existem mais e que nenhuma região usa.</summary>
        public static void ApagarTiposSemUso(Document doc, ISet<string> emUso)
        {
            var usados = new FilteredElementCollector(doc).OfClass(typeof(FilledRegion)).Select(regiao => regiao.GetTypeId()).ToHashSet();
            var sobrando = new FilteredElementCollector(doc).OfClass(typeof(FilledRegionType)).Cast<FilledRegionType>()
                .Where(tipo => tipo.Name.StartsWith(AgrupadorDeNiveis.PrefixoDosNomes, StringComparison.Ordinal)
                    && !emUso.Contains(tipo.Name) && !usados.Contains(tipo.Id))
                .Select(tipo => tipo.Id)
                .ToList();
            if (sobrando.Count > 0)
                doc.Delete(sobrando);
        }

        /// <summary>Propriedade que alguns tipos não aceitam mudar (ex.: fundo): segue com o valor que tinha.</summary>
        private static bool Tentar(Action mudar)
        {
            try
            {
                mudar();
                return true;
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException)
            {
                return false;
            }
        }
    }
}
