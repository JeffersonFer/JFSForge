using Autodesk.Revit.DB;
using JFSForge.Revit.Services.Elevacoes;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Geometria;
using JFSForge.Core.PrimeiraFiada.Nos;
using JFSForge.Revit.Domain;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>Parede do Revit já convertida para o Core: eixo e largura do núcleo, em centímetros.</summary>
    internal sealed class ParedeLida
    {
        public Wall Parede { get; }
        public EixoDeParede Eixo { get; }

        /// <summary>Cota da base da parede (cm), onde a 1ª fiada começa.</summary>
        public double CotaDaBaseCm { get; }

        public ParedeLida(Wall parede, EixoDeParede eixo, double cotaDaBaseCm)
        {
            Parede = parede;
            Eixo = eixo;
            CotaDaBaseCm = cotaDaBaseCm;
        }
    }

    /// <summary>
    /// Lê paredes do Revit para a 1ª fiada (D3): o eixo é a <b>linha central</b> da parede (pela geometria), qualquer
    /// que seja a linha de localização — centro ou face. As paredes do template não têm acabamentos, então a largura é
    /// a largura da parede. A parede não é movida, o eixo só é calculado.
    /// </summary>
    internal static class LeitorDeParedes
    {
        public static double EmCentimetros(double valorInterno)
            => UnitUtils.ConvertFromInternalUnits(valorInterno, UnitTypeId.Centimeters);

        public static double EmUnidadesInternas(double valorEmCentimetros)
            => UnitUtils.ConvertToInternalUnits(valorEmCentimetros, UnitTypeId.Centimeters);

        /// <summary>Id do eixo de uma parede: o ElementId em texto (é como as paredes aparecem no Core).</summary>
        public static string IdDoEixo(Wall parede) => parede.Id.Value.ToString();

        /// <summary>Converte a parede; devolve null (e um aviso) se ela não puder ser usada.</summary>
        public static ParedeLida? Ler(Wall parede, List<string> avisos)
        {
            var nomeDaParede = $"{NomesDasParedes.De(parede.Document, parede.Id)} ({parede.WallType.Name})";

            if (parede.IsStackedWall)
            {
                avisos.Add($"{nomeDaParede}: parede empilhada não é suportada; ignorada.");
                return null;
            }

            if (parede.Location is not LocationCurve localizacao || localizacao.Curve is not Line linhaDeLocalizacao)
            {
                avisos.Add($"{nomeDaParede}: só paredes retas são suportadas; ignorada.");
                return null;
            }

            // As paredes do template não têm acabamentos: o eixo é a linha central da parede, qualquer que seja a linha
            // de localização (centro ou face). Pegamos o centro pela geometria do sólido — robusto ao flip e à face,
            // sem depender de Orientation nem da análise de camadas.
            var centroDaParede = CentroEmPlanta(parede);
            if (centroDaParede == null)
            {
                avisos.Add($"{nomeDaParede}: não foi possível ler a geometria; ignorada.");
                return null;
            }

            var direcao = (linhaDeLocalizacao.GetEndPoint(1) - linhaDeLocalizacao.GetEndPoint(0)).Normalize();
            var perpendicular = direcao.CrossProduct(XYZ.BasisZ).Normalize();
            var ateOCentro = perpendicular * (centroDaParede - linhaDeLocalizacao.GetEndPoint(0)).DotProduct(perpendicular);

            var inicio = linhaDeLocalizacao.GetEndPoint(0) + ateOCentro;
            var fim = linhaDeLocalizacao.GetEndPoint(1) + ateOCentro;

            var eixo = new EixoDeParede(
                IdDoEixo(parede),
                new Vetor2(EmCentimetros(inicio.X), EmCentimetros(inicio.Y)),
                new Vetor2(EmCentimetros(fim.X), EmCentimetros(fim.Y)),
                Math.Round(EmCentimetros(parede.Width), 2),
                ordem: parede.Id.Value) { Nome = NomesDasParedes.De(parede.Document, parede.Id) };

            var cotaDaBaseCm = EmCentimetros(CotaDaBase(parede));
            eixo = eixo.ComAberturas(LeitorDeAberturas.Ler(parede, eixo, cotaDaBaseCm, avisos));

            return new ParedeLida(parede, eixo, cotaDaBaseCm);
        }

        /// <summary>Centro da parede em planta, pela geometria do sólido (robusto à linha de localização e ao flip).</summary>
        private static XYZ? CentroEmPlanta(Wall parede)
        {
            var opcoes = new Options { ComputeReferences = false, DetailLevel = ViewDetailLevel.Medium };
            foreach (var objeto in parede.get_Geometry(opcoes))
                if (objeto is Solid solido && solido.Volume > 1e-6)
                    return solido.ComputeCentroid();
            return null;
        }

        private static double CotaDaBase(Wall parede)
            => parede.get_BoundingBox(null)?.Min.Z ?? 0;

        /// <summary>
        /// Vizinhas (D2, D5): paredes estruturais não selecionadas, perto em planta (caixa das selecionadas + margem)
        /// e que cruzam a faixa de altura da 1ª fiada de alguma selecionada (descarta outros pavimentos).
        /// </summary>
        public static List<Wall> BuscarVizinhas(Document documento, IReadOnlyList<ParedeLida> selecionadas, ConfiguracaoPrimeiraFiada configuracao)
        {
            if (selecionadas.Count == 0)
                return new List<Wall>();

            var margem = EmUnidadesInternas(configuracao.Tolerancias.MargemDeVizinhasCm);
            var umCentimetro = EmUnidadesInternas(1);
            var alturaDaFiada = EmUnidadesInternas(configuracao.AlturaDaFiadaCm);

            var caixas = selecionadas.Select(parede => parede.Parede.get_BoundingBox(null)).Where(caixa => caixa != null).ToList();
            var cotasDasBases = selecionadas.Select(parede => EmUnidadesInternas(parede.CotaDaBaseCm)).ToList();

            var minimo = new XYZ(caixas.Min(caixa => caixa.Min.X) - margem, caixas.Min(caixa => caixa.Min.Y) - margem, cotasDasBases.Min() + umCentimetro);
            var maximo = new XYZ(caixas.Max(caixa => caixa.Max.X) + margem, caixas.Max(caixa => caixa.Max.Y) + margem, cotasDasBases.Max() + alturaDaFiada - umCentimetro);

            var idsSelecionados = new HashSet<ElementId>(selecionadas.Select(parede => parede.Parede.Id));

            return new FilteredElementCollector(documento)
                .OfClass(typeof(Wall))
                .WherePasses(new BoundingBoxIntersectsFilter(new Outline(minimo, maximo)))
                .Cast<Wall>()
                .Where(parede => !idsSelecionados.Contains(parede.Id))
                .Where(RevitElementoIdentificador.IsParedeEstrutural)
                .Where(parede => CruzaAFaixaDeAlgumaSelecionada(parede, cotasDasBases, umCentimetro, alturaDaFiada))
                .ToList();
        }

        private static bool CruzaAFaixaDeAlgumaSelecionada(Wall parede, List<double> cotasDasBases, double umCentimetro, double alturaDaFiada)
        {
            var caixa = parede.get_BoundingBox(null);
            if (caixa == null)
                return false;

            return cotasDasBases.Any(cotaDaBase =>
                caixa.Min.Z < cotaDaBase + alturaDaFiada - umCentimetro &&
                caixa.Max.Z > cotaDaBase + umCentimetro);
        }
    }
}
