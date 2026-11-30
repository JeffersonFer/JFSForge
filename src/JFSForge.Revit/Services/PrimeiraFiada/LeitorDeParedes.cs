using Autodesk.Revit.DB;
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
    /// Lê paredes do Revit para a 1ª fiada (D3): eixo e largura do <b>núcleo</b> (camadas estruturais do tipo),
    /// qualquer que seja a linha de localização. A parede não é movida, o eixo só é calculado.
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
            var nomeDaParede = $"Parede {parede.Id.Value} ({parede.WallType.Name})";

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

            var estrutura = parede.WallType.GetCompoundStructure();
            if (estrutura == null)
            {
                avisos.Add($"{nomeDaParede}: tipo sem estrutura de camadas; ignorada.");
                return null;
            }

            var (deslocamentoDoNucleo, larguraDoNucleo) = NucleoEmRelacaoAoCentro(estrutura, nomeDaParede, avisos);
            var deslocamentoDaLocalizacao = LinhaDeLocalizacaoEmRelacaoAoCentro(parede, estrutura, deslocamentoDoNucleo, larguraDoNucleo);

            // Orientation aponta para o lado externo; os deslocamentos acima são medidos nesse sentido.
            var lateralExterna = new XYZ(parede.Orientation.X, parede.Orientation.Y, 0).Normalize();
            var correcaoAteONucleo = lateralExterna * (deslocamentoDoNucleo - deslocamentoDaLocalizacao);

            var inicio = linhaDeLocalizacao.GetEndPoint(0) + correcaoAteONucleo;
            var fim = linhaDeLocalizacao.GetEndPoint(1) + correcaoAteONucleo;

            var eixo = new EixoDeParede(
                IdDoEixo(parede),
                new Vetor2(EmCentimetros(inicio.X), EmCentimetros(inicio.Y)),
                new Vetor2(EmCentimetros(fim.X), EmCentimetros(fim.Y)),
                Math.Round(EmCentimetros(larguraDoNucleo), 2),
                ordem: parede.Id.Value);

            var cotaDaBaseCm = EmCentimetros(CotaDaBase(parede));
            eixo = eixo.ComAberturas(LeitorDeAberturas.Ler(parede, eixo, cotaDaBaseCm, avisos));

            return new ParedeLida(parede, eixo, cotaDaBaseCm);
        }

        /// <summary>
        /// Centro do núcleo e sua largura, em unidades internas. Deslocamento medido a partir do centro da parede,
        /// positivo para o lado externo (as camadas vêm da externa para a interna).
        /// </summary>
        private static (double deslocamento, double largura) NucleoEmRelacaoAoCentro(CompoundStructure estrutura, string nomeDaParede, List<string> avisos)
        {
            var larguraTotal = estrutura.GetWidth();
            var primeiraCamadaDoNucleo = estrutura.GetFirstCoreLayerIndex();
            var ultimaCamadaDoNucleo = estrutura.GetLastCoreLayerIndex();

            if (primeiraCamadaDoNucleo < 0 || ultimaCamadaDoNucleo < primeiraCamadaDoNucleo)
            {
                avisos.Add($"{nomeDaParede}: tipo sem núcleo definido; usada a largura total.");
                return (0, larguraTotal);
            }

            var larguraAntesDoNucleo = 0.0;
            for (var camada = 0; camada < primeiraCamadaDoNucleo; camada++)
                larguraAntesDoNucleo += estrutura.GetLayerWidth(camada);

            var larguraDoNucleo = 0.0;
            for (var camada = primeiraCamadaDoNucleo; camada <= ultimaCamadaDoNucleo; camada++)
                larguraDoNucleo += estrutura.GetLayerWidth(camada);

            var deslocamento = larguraTotal / 2 - larguraAntesDoNucleo - larguraDoNucleo / 2;
            return (deslocamento, larguraDoNucleo);
        }

        /// <summary>Onde está a linha de localização, medida do centro da parede (positivo para o lado externo).</summary>
        private static double LinhaDeLocalizacaoEmRelacaoAoCentro(Wall parede, CompoundStructure estrutura, double deslocamentoDoNucleo, double larguraDoNucleo)
        {
            var larguraTotal = estrutura.GetWidth();
            var linhaDeLocalizacao = (WallLocationLine)parede.get_Parameter(BuiltInParameter.WALL_KEY_REF_PARAM).AsInteger();

            return linhaDeLocalizacao switch
            {
                WallLocationLine.CoreCenterline => deslocamentoDoNucleo,
                WallLocationLine.FinishFaceExterior => larguraTotal / 2,
                WallLocationLine.FinishFaceInterior => -larguraTotal / 2,
                WallLocationLine.CoreExterior => deslocamentoDoNucleo + larguraDoNucleo / 2,
                WallLocationLine.CoreInterior => deslocamentoDoNucleo - larguraDoNucleo / 2,
                _ => 0, // WallCenterline
            };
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
