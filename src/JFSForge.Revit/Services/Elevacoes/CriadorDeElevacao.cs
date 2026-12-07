using Autodesk.Revit.DB;
using JFSForge.Core.Elevacoes;
using JFSForge.Core.PrimeiraFiada.Geometria;

namespace JFSForge.Revit.Services.Elevacoes
{
    /// <summary>Eixo das paredes em planta (cm) e o teste de alinhamento com a referência de um conjunto.</summary>
    internal static class EixoDaParede
    {
        /// <summary>Início e fim do eixo em planta, em cm; null se a parede não é reta.</summary>
        public static (Vetor2 Inicio, Vetor2 Fim)? Reto(Wall parede)
        {
            if (parede.Location is not LocationCurve { Curve: Line linha })
                return null;

            var inicio = linha.GetEndPoint(0);
            var fim = linha.GetEndPoint(1);
            return (new Vetor2(Unidades.EmCm(inicio.X), Unidades.EmCm(inicio.Y)), new Vetor2(Unidades.EmCm(fim.X), Unidades.EmCm(fim.Y)));
        }

        /// <summary>Por que a parede não pode entrar na elevação da referência; null se pode.</summary>
        public static string? MotivoParaNaoAlinhar(Wall referencia, Wall parede)
        {
            if (Reto(referencia) is not { } eixoDaReferencia)
                return "a parede de referência não é reta";
            if (Reto(parede) is not { } eixo)
                return "a parede não é reta";

            return AlinhamentoDeParedes.Motivo(eixoDaReferencia.Inicio, eixoDaReferencia.Fim, eixo.Inicio, eixo.Fim);
        }
    }

    /// <summary>
    /// Cria o marcador e a elevação de um conjunto de paredes: o marcador fica do lado de dentro da referência
    /// (oposto à orientação dela), no meio do trecho que todas as paredes ocupam, olhando para elas.
    /// </summary>
    internal static class CriadorDeElevacao
    {
        private const int Escala = 50;
        private static readonly double FolgaDaFace = Unidades.Cm(0.5);

        /// <summary>
        /// Recorte distante da elevação de um conjunto: a parede mais fina + 0,5 cm (0,25 antes da face, onde fica o
        /// marcador, e 0,25 depois). A mais fina já mostra tudo; ir mais fundo pegaria o que está atrás dela quando ela
        /// segue uma mais grossa (o template e as famílias contam com isso).
        /// </summary>
        public static double FundoDoConjunto(IEnumerable<Wall> paredes) => paredes.Min(parede => parede.Width) + FolgaDaFace;

        public static ViewFamilyType? TipoDeElevacao(Document doc) =>
            new FilteredElementCollector(doc)
                .OfClass(typeof(ViewFamilyType))
                .Cast<ViewFamilyType>()
                .FirstOrDefault(tipo => tipo.ViewFamily == ViewFamily.Elevation);

        /// <summary>Cria numa transação já aberta. A planta é onde o marcador aparece (tem de ser uma vista de planta).</summary>
        public static ViewSection Criar(Document doc, ViewFamilyType tipo, View planta, Wall referencia, IReadOnlyCollection<Wall> paredes)
        {
            var curva = ((LocationCurve)referencia.Location).Curve;
            var centro = CentroDoConjunto(referencia, curva, paredes);
            var orientacao = referencia.Orientation.Normalize();
            var afastamento = (referencia.Width + FolgaDaFace) / 2;
            var pontoDoMarcador = centro - orientacao * afastamento;

            // Direção do meio da parede para o marcador, no plano.
            var direcao = new XYZ(pontoDoMarcador.X - centro.X, pontoDoMarcador.Y - centro.Y, 0).Normalize();
            var vista = CriarOlhando(doc, tipo, planta, pontoDoMarcador, direcao);

            if (vista.get_Parameter(BuiltInParameter.VIEWER_BOUND_OFFSET_FAR) is { IsReadOnly: false } recorteDistante)
                recorteDistante.Set(FundoDoConjunto(paredes.Append(referencia)));

            vista.CropBoxActive = true;
            vista.CropBoxVisible = true;
            return vista;
        }

        /// <summary>
        /// Marcador em <paramref name="pontoDoMarcador"/> com a elevação cuja direção de vista (para quem olha) é
        /// <paramref name="direcao"/>, no plano.
        /// </summary>
        private static ViewSection CriarOlhando(Document doc, ViewFamilyType tipo, View planta, XYZ pontoDoMarcador, XYZ direcao)
        {
            // Índice do marcador cujo eixo (±X/±Y) está mais perto da direção; paredes inclinadas giram o marcador pelo resto.
            int indice;
            XYZ eixoDoIndice;
            if (Math.Abs(direcao.X) >= Math.Abs(direcao.Y))
            {
                indice = direcao.X > 0 ? 0 : 2;
                eixoDoIndice = direcao.X > 0 ? XYZ.BasisX : -XYZ.BasisX;
            }
            else
            {
                indice = direcao.Y > 0 ? 3 : 1;
                eixoDoIndice = direcao.Y > 0 ? XYZ.BasisY : -XYZ.BasisY;
            }

            var angulo = eixoDoIndice.AngleOnPlaneTo(direcao, XYZ.BasisZ);
            if (angulo > Math.PI)
                angulo -= 2 * Math.PI;

            var marcador = ElevationMarker.CreateElevationMarker(doc, tipo.Id, pontoDoMarcador, Escala);
            var vista = marcador.CreateElevation(doc, planta.Id, indice);

            if (Math.Abs(angulo) > 1e-6)
            {
                var eixoDeGiro = Line.CreateBound(pontoDoMarcador, pontoDoMarcador + XYZ.BasisZ);
                ElementTransformUtils.RotateElement(doc, marcador.Id, eixoDeGiro, angulo);
            }
            return vista;
        }

        /// <summary>Meio do trecho que as paredes ocupam na reta da referência (parede curva: o meio dela).</summary>
        private static XYZ CentroDoConjunto(Wall referencia, Curve curva, IReadOnlyCollection<Wall> paredes)
        {
            if (curva is not Line linha || EixoDaParede.Reto(referencia) is not { } eixo)
                return curva.Evaluate(0.5, true);

            var outras = paredes
                .Where(parede => parede.Id != referencia.Id)
                .Select(EixoDaParede.Reto)
                .OfType<(Vetor2 Inicio, Vetor2 Fim)>();
            var (inicio, fim) = AlinhamentoDeParedes.TrechoAoLongoDaReferencia(eixo.Inicio, eixo.Fim, outras);
            return linha.GetEndPoint(0) + linha.Direction * Unidades.Cm((inicio + fim) / 2);
        }
    }
}
