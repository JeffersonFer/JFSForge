using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PrototipoColmeia
{
    /// <summary>
    /// Gera os ícones do ribbon do agrupador no estilo dos ícones do plugin (contorno verde-escuro, blocos teal, destaque
    /// azul): <c>--icones &lt;pasta&gt;</c>. Editor desligado = hexágonos vazados; ligado = preenchidos com o centro azul.
    /// </summary>
    internal static class IconesDoAgrupador
    {
        private static readonly Color Contorno = Cor("#06533F");
        private static readonly Color Bloco = Cor("#13E8AF");
        private static readonly Color BlocoEscuro = Cor("#0FC392");
        private static readonly Color Azul = Cor("#2BB8E8");
        private static readonly Color Vazio = Cor("#E9FBF5");

        public static void Gerar(string pasta)
        {
            Directory.CreateDirectory(pasta);
            foreach (var tamanho in new[] { 32, 16 })
            {
                Salvar(Path.Combine(pasta, $"EditorDeGrupos{tamanho}.png"), tamanho, dc => Colmeia(dc, tamanho, ligado: false));
                Salvar(Path.Combine(pasta, $"EditorDeGruposLigado{tamanho}.png"), tamanho, dc => Colmeia(dc, tamanho, ligado: true));
                Salvar(Path.Combine(pasta, $"AgrupadorAvancado{tamanho}.png"), tamanho, dc => Replica(dc, tamanho));
            }
        }

        /// <summary>Três hexágonos como o núcleo da colmeia (um em cima, dois embaixo).</summary>
        private static void Colmeia(DrawingContext dc, int tamanho, bool ligado)
        {
            var s = tamanho / 32.0;
            var r = 7.6 * s;
            var w = Math.Sqrt(3) * r;
            var cy = 16 * s + 0.75 * r * 0.5;
            var centros = new[]
            {
                new Point(16 * s, cy - 0.75 * r * 1.5 + 0.4 * s),   // em cima (centro da colmeia)
                new Point(16 * s - w / 2, cy + 0.75 * r * 0.5 + 0.4 * s),
                new Point(16 * s + w / 2, cy + 0.75 * r * 0.5 + 0.4 * s),
            };
            var caneta = new Pen(new SolidColorBrush(Contorno), tamanho == 16 ? 1.1 : 1.6) { LineJoin = PenLineJoin.Round };
            for (var i = 0; i < centros.Length; i++)
            {
                var preenchimento = !ligado ? Vazio : i == 0 ? Azul : i == 1 ? Bloco : BlocoEscuro;
                dc.DrawGeometry(new SolidColorBrush(preenchimento), caneta, Hexagono(centros[i], r - 0.6 * s));
            }
            if (ligado)
            {
                // Brilho no hexágono central: ponto claro, lê-se como "ativo" até em 16 px.
                dc.DrawEllipse(new SolidColorBrush(Colors.White), null, centros[0], 1.9 * s, 1.9 * s);
            }
        }

        /// <summary>Parede de blocos e a cópia dela (contorno só), com a seta azul de replicação.</summary>
        private static void Replica(DrawingContext dc, int tamanho)
        {
            var s = tamanho / 32.0;
            var caneta = new Pen(new SolidColorBrush(Contorno), tamanho == 16 ? 1 : 1.3);
            Parede(dc, new Rect(1.5 * s, 3 * s, 16 * s, 10 * s), cheia: true, caneta, tamanho);
            Parede(dc, new Rect(14.5 * s, 19 * s, 16 * s, 10 * s), cheia: false, caneta, tamanho);

            // Seta curva da original para a cópia.
            var seta = new StreamGeometry();
            using (var g = seta.Open())
            {
                g.BeginFigure(new Point(6 * s, 15.5 * s), false, false);
                g.QuadraticBezierTo(new Point(6 * s, 24 * s), new Point(11.5 * s, 24 * s), true, true);
            }
            dc.DrawGeometry(null, new Pen(new SolidColorBrush(Azul), tamanho == 16 ? 1.6 : 2.4) { StartLineCap = PenLineCap.Round }, seta);
            var ponta = new StreamGeometry();
            using (var g = ponta.Open())
            {
                g.BeginFigure(new Point(13.5 * s, 24 * s), true, true);
                g.LineTo(new Point(9.5 * s, 20.6 * s), true, true);
                g.LineTo(new Point(9.5 * s, 27.4 * s), true, true);
            }
            dc.DrawGeometry(new SolidColorBrush(Azul), null, ponta);
        }

        /// <summary>Duas fiadas defasadas (meio bloco), como os outros ícones de alvenaria.</summary>
        private static void Parede(DrawingContext dc, Rect area, bool cheia, Pen caneta, int tamanho)
        {
            var altura = area.Height / 2;
            var blocos = tamanho == 16 ? 1 : 2;
            var largura = area.Width / blocos;
            for (var fiada = 0; fiada < 2; fiada++)
            {
                var y = area.Top + fiada * altura;
                var inicio = area.Left - (fiada == 1 ? largura / 2 : 0);
                for (var x = inicio; x < area.Right - 0.01; x += largura)
                {
                    var esquerda = Math.Max(x, area.Left);
                    var direita = Math.Min(x + largura, area.Right);
                    var cor = cheia ? (fiada == 0 ? Bloco : BlocoEscuro) : Vazio;
                    dc.DrawRectangle(new SolidColorBrush(cor), caneta, new Rect(esquerda, y, direita - esquerda, altura));
                }
            }
        }

        private static Geometry Hexagono(Point centro, double raio)
        {
            var figura = new PathFigure { IsClosed = true, IsFilled = true };
            for (var i = 0; i < 6; i++)
            {
                var angulo = Math.PI / 180 * (60 * i - 90);
                var ponto = new Point(centro.X + raio * Math.Cos(angulo), centro.Y + raio * Math.Sin(angulo));
                if (i == 0) figura.StartPoint = ponto; else figura.Segments.Add(new LineSegment(ponto, true));
            }
            return new PathGeometry(new[] { figura });
        }

        private static void Salvar(string caminho, int tamanho, Action<DrawingContext> desenhar)
        {
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
                desenhar(dc);
            var bitmap = new RenderTargetBitmap(tamanho, tamanho, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            var codificador = new PngBitmapEncoder();
            codificador.Frames.Add(BitmapFrame.Create(bitmap));
            using var arquivo = File.Create(caminho);
            codificador.Save(arquivo);
        }

        private static Color Cor(string hex) => (Color)ColorConverter.ConvertFromString(hex);
    }
}
