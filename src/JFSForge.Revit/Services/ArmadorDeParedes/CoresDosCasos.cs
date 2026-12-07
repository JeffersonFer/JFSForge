using System.Globalization;
using Autodesk.Revit.DB;

namespace JFSForge.Revit.Services.ArmadorDeParedes
{
    /// <summary>
    /// Pinta as paredes de cada caso com a cor do card (sobreposição gráfica por elemento, preenchimento sólido) na
    /// vista ativa. Guarda a sobreposição que cada parede tinha antes para devolvê-la ao limpar (ao fechar a janela).
    /// Uma instância por janela.
    /// </summary>
    internal sealed class CoresDosCasos
    {
        /// <summary>Por vista: a sobreposição original de cada parede pintada.</summary>
        private readonly Dictionary<ElementId, Dictionary<ElementId, OverrideGraphicSettings>> _originais = new();

        public bool TemCores => _originais.Count > 0;

        /// <summary>Troca as cores atuais pelas destes casos na vista (lista vazia = só limpa). Abre a própria transação.</summary>
        public void Aplicar(Document doc, View vista, IReadOnlyList<(string corHex, IReadOnlyList<ElementId> paredes)> casos)
        {
            if (casos.Count == 0 && !TemCores)
                return;

            using var transacao = new Transaction(doc, "Armador de Paredes · cores dos casos");
            transacao.Start();

            Restaurar(doc);

            if (casos.Count > 0 && vista.AreGraphicsOverridesAllowed())
            {
                var solido = PreenchimentoSolido(doc);
                var originaisDaVista = new Dictionary<ElementId, OverrideGraphicSettings>();
                foreach (var (corHex, paredes) in casos)
                {
                    var sobreposicao = Sobreposicao(Cor(corHex), solido);
                    foreach (var id in paredes.Where(id => doc.GetElement(id) is Wall))
                    {
                        if (!originaisDaVista.ContainsKey(id))
                            originaisDaVista[id] = vista.GetElementOverrides(id);
                        vista.SetElementOverrides(id, sobreposicao);
                    }
                }

                if (originaisDaVista.Count > 0)
                    _originais[vista.Id] = originaisDaVista;
            }

            transacao.Commit();
        }

        /// <summary>Devolve as paredes à sobreposição de antes. Abre a própria transação.</summary>
        public void Limpar(Document doc)
        {
            if (!TemCores)
                return;

            using var transacao = new Transaction(doc, "Armador de Paredes · tirar cores dos casos");
            transacao.Start();
            Restaurar(doc);
            transacao.Commit();
        }

        private void Restaurar(Document doc)
        {
            foreach (var (vistaId, originais) in _originais)
            {
                if (doc.GetElement(vistaId) is not View vista)
                    continue;

                foreach (var (paredeId, original) in originais)
                {
                    if (doc.GetElement(paredeId) != null)
                        vista.SetElementOverrides(paredeId, original);
                }
            }

            _originais.Clear();
        }

        private static OverrideGraphicSettings Sobreposicao(Color cor, FillPatternElement? solido)
        {
            var sobreposicao = new OverrideGraphicSettings()
                .SetProjectionLineColor(cor)
                .SetCutLineColor(cor);

            if (solido == null)
                return sobreposicao;

            return sobreposicao
                .SetSurfaceForegroundPatternId(solido.Id)
                .SetSurfaceForegroundPatternColor(cor)
                .SetCutForegroundPatternId(solido.Id)
                .SetCutForegroundPatternColor(cor);
        }

        private static FillPatternElement? PreenchimentoSolido(Document doc) =>
            new FilteredElementCollector(doc)
                .OfClass(typeof(FillPatternElement))
                .Cast<FillPatternElement>()
                .FirstOrDefault(padrao => padrao.GetFillPattern().IsSolidFill);

        /// <summary>"#rrggbb" → cor do Revit (cinza se inválida).</summary>
        private static Color Cor(string hex)
        {
            var texto = hex.TrimStart('#');
            if (texto.Length != 6 || !int.TryParse(texto, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var valor))
                return new Color(128, 128, 128);

            return new Color((byte)(valor >> 16), (byte)((valor >> 8) & 0xFF), (byte)(valor & 0xFF));
        }
    }
}
