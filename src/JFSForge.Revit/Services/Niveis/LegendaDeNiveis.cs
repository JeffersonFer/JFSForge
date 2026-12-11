using Autodesk.Revit.DB;
using JFSForge.Core.Niveis;

namespace JFSForge.Revit.Services.Niveis
{
    /// <summary>
    /// Desenha a legenda dos níveis na vista achada por <see cref="VistaDaLegenda"/>: título e, por nível, um retângulo
    /// ou círculo (região preenchida na cor do nível; vazia nos "não colorir") com a cota ao lado. Só o que a ferramenta
    /// desenhou antes (ids guardados) é apagado ao refazer: notas, logos e linhas postos à mão na legenda ficam.
    /// </summary>
    internal static class LegendaDeNiveis
    {
        // Medidas em mm de papel (multiplicadas pela escala da vista).
        private const double AlturaMinimaDoTexto = 2.0;
        private const double FormaPorAlturaDoTexto = 1.8;   // altura (e diâmetro) da forma = altura do texto × isto
        private const double FormaMinima = 5.0;
        private const double RetanguloPorAltura = 2.4;      // largura do retângulo = altura × isto
        private const double EspacoMinimoEntreLinhas = 3.0;
        private const double EspacoDepoisDoTitulo = 4.0;
        private const double EspacoAteOTexto = 3.0;

        /// <summary>Redesenha (transação aberta) e atualiza em <paramref name="desenhada"/> a vista e os ids desenhados.</summary>
        public static void Desenhar(Document doc, View vista, IReadOnlyList<NivelAgrupado> niveis, IReadOnlyDictionary<int, string> cores,
            ConfiguracaoDaLegenda legenda, LegendaDesenhada desenhada)
        {
            ApagarDesenhoAnterior(doc, desenhada.Ids);
            doc.Regenerate();

            var mm = Unidades.Mm(1) * vista.Scale; // 1 mm no papel
            var tipoDoTitulo = EstilosDaLegenda.TipoDeTexto(doc, legenda.TipoDeTextoDoTitulo);
            var tipoDosNiveis = EstilosDaLegenda.TipoDeTexto(doc, legenda.TipoDeTextoDosNiveis);
            var alturaDoTexto = Math.Max(AlturaMinimaDoTexto, EstilosDaLegenda.AlturaEmMm(doc, tipoDosNiveis));
            var altura = Math.Max(FormaMinima, alturaDoTexto * FormaPorAlturaDoTexto);
            var largura = legenda.Forma == FormaDaLegenda.Circulo ? altura : altura * RetanguloPorAltura;
            var passo = altura + Math.Max(EspacoMinimoEntreLinhas, alturaDoTexto);

            var solido = GraficosDeNiveis.PreenchimentoSolido(doc);
            var borda = EstilosDaLegenda.Borda(doc, legenda.LinhaDaBorda);
            var bordaDaVazia = EstilosDaLegenda.BordaVisivel(doc, legenda.LinhaDaBorda);
            var desenhados = new List<long>();
            var tiposEmUso = new HashSet<string>();

            var y = 0.0; // topo da próxima linha, em mm de papel
            var titulo = legenda.Titulo.Trim();
            if (titulo.Length > 0)
            {
                desenhados.Add(TextNote.Create(doc, vista.Id, XYZ.Zero, titulo, tipoDoTitulo).Id.Value);
                var alturaDoTitulo = Math.Max(AlturaMinimaDoTexto, EstilosDaLegenda.AlturaEmMm(doc, tipoDoTitulo));
                y = -(alturaDoTitulo * FormaPorAlturaDoTexto * titulo.Split('\n').Length + EspacoDepoisDoTitulo);
            }

            foreach (var nivel in niveis)
            {
                tiposEmUso.Add(nivel.Nome);
                var colorido = cores.TryGetValue(nivel.CotaMm, out var cor);
                var tipo = EstilosDaLegenda.TipoDeRegiao(doc, nivel.Nome, colorido ? GraficosDeNiveis.Cor(cor!) : null, solido);

                var forma = legenda.Forma == FormaDaLegenda.Circulo
                    ? Circulo(new XYZ(altura / 2 * mm, (y - altura / 2) * mm, 0), altura / 2 * mm)
                    : Retangulo(0, (y - altura) * mm, largura * mm, y * mm);
                var regiao = FilledRegion.Create(doc, tipo, vista.Id, new List<CurveLoop> { forma });
                if ((colorido ? borda : bordaDaVazia) is ElementId estilo)
                    regiao.SetLineStyleId(estilo);
                desenhados.Add(regiao.Id.Value);

                // Texto alinhado ao meio da forma (a posição da nota é o canto de cima).
                var topoDoTexto = y - (altura - alturaDoTexto) / 2;
                var posicao = new XYZ((largura + EspacoAteOTexto) * mm, topoDoTexto * mm, 0);
                desenhados.Add(TextNote.Create(doc, vista.Id, posicao, nivel.Rotulo, tipoDosNiveis).Id.Value);
                y -= passo;
            }

            desenhada.IdUnicoDaVista = vista.UniqueId;
            desenhada.NomeConfigurado = legenda.NomeEmUso;
            desenhada.Ids = desenhados;

            EstilosDaLegenda.ApagarTiposSemUso(doc, tiposEmUso);
        }

        /// <summary>Apaga os textos e regiões que a ferramenta desenhou antes, onde estiverem.</summary>
        private static void ApagarDesenhoAnterior(Document doc, IEnumerable<long> ids)
        {
            var nossos = ids
                .Select(id => doc.GetElement(new ElementId(id)))
                .Where(elemento => elemento is TextNote or FilledRegion)
                .Select(elemento => elemento!.Id)
                .ToList();
            if (nossos.Count > 0)
                doc.Delete(nossos);
        }

        private static CurveLoop Retangulo(double x0, double y0, double x1, double y1)
        {
            var a = new XYZ(x0, y0, 0);
            var b = new XYZ(x1, y0, 0);
            var c = new XYZ(x1, y1, 0);
            var d = new XYZ(x0, y1, 0);
            return CurveLoop.Create(new List<Curve> { Line.CreateBound(a, b), Line.CreateBound(b, c), Line.CreateBound(c, d), Line.CreateBound(d, a) });
        }

        /// <summary>Círculo em duas meias-voltas (a região preenchida não aceita um arco fechado só).</summary>
        private static CurveLoop Circulo(XYZ centro, double raio) =>
            CurveLoop.Create(new List<Curve>
            {
                Arc.Create(centro, raio, 0, Math.PI, XYZ.BasisX, XYZ.BasisY),
                Arc.Create(centro, raio, Math.PI, 2 * Math.PI, XYZ.BasisX, XYZ.BasisY),
            });
    }
}
