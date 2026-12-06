using Autodesk.Revit.DB;
using static JFSForge.Revit.Services.ArmadorDeParedes.Unidades;
using P = JFSForge.Revit.Services.ArmadorDeParedes.ParametrosDoAco;

namespace JFSForge.Revit.Services.ArmadorDeParedes
{
    /// <summary>
    /// Detalhamento (DETALHAMENTO, H_DETALHE) do aço horizontal de uma parede, depois de criado e regenerado.
    /// <list type="bullet">
    /// <item>Camadas: as cotas distintas das barras detalhadas da parede, da mais alta (camada 1) para a mais baixa.
    /// H_DETALHE = cota da barra − cota de referência + camada × espaçamento.</item>
    /// <item>Repetidas (mesma assinatura e mesma posição em planta, só a cota muda): só a mais alta é detalhada.</item>
    /// <item>Emenda: barras vizinhas desencontram o H_DETALHE (uma sim, uma não) para as linhas não se sobreporem.</item>
    /// </list>
    /// </summary>
    internal static class DetalhadorDeBarras
    {
        private static readonly double ToleranciaEmPlanta = Cm(0.5);

        /// <param name="cotaDeReferencia">Cota (absoluta) da referência do detalhamento da parede.</param>
        /// <param name="espacamento">Distância entre camadas.</param>
        /// <param name="desencontro">Quanto as barras ímpares de uma emenda sobem.</param>
        /// <param name="toleranciaZ">Cotas mais próximas que isso são a mesma camada.</param>
        public static void Detalhar(IReadOnlyList<BarraCriada> barras, double cotaDeReferencia, double espacamento, double desencontro, double toleranciaZ)
        {
            if (barras.Count == 0)
                return;

            // Evita que ruído de ponto flutuante entre caminhos de cálculo diferentes (cinta e verga) crie camadas falsas.
            double Cota(BarraCriada barra) => Math.Round(barra.Posicao.Z / toleranciaZ, MidpointRounding.AwayFromZero) * toleranciaZ;

            var repetidas = Repetidas(barras, Cota);

            var cotasDetalhadas = barras
                .Where(barra => !repetidas.Contains(barra.Aco.Id))
                .Select(Cota)
                .Distinct()
                .OrderByDescending(cota => cota)
                .ToList();

            foreach (var barra in barras)
            {
                if (repetidas.Contains(barra.Aco.Id))
                {
                    P.Definir(barra.Aco, P.Detalhamento, 0);
                    continue;
                }

                double cota = Cota(barra);
                int camada = cotasDetalhadas.Count(outra => outra > cota + 1e-9) + 1;
                double hDetalhe = barra.Posicao.Z - cotaDeReferencia + camada * espacamento + (barra.Desencontrada ? desencontro : 0);

                P.Definir(barra.Aco, P.HDetalhe, hDetalhe);
                P.Definir(barra.Aco, P.Detalhamento, 1);
            }
        }

        /// <summary>Barras iguais a outra mais alta na mesma posição em planta: não são detalhadas.</summary>
        private static HashSet<ElementId> Repetidas(IReadOnlyList<BarraCriada> barras, Func<BarraCriada, double> cota)
        {
            var grupos = new List<(XYZ posicao, Assinatura assinatura, List<BarraCriada> barras)>();
            foreach (var barra in barras)
            {
                var assinatura = Assinatura.De(barra.Aco);
                var grupo = grupos.FindIndex(g =>
                    g.assinatura.Equals(assinatura) &&
                    Math.Abs(g.posicao.X - barra.Posicao.X) <= ToleranciaEmPlanta &&
                    Math.Abs(g.posicao.Y - barra.Posicao.Y) <= ToleranciaEmPlanta);

                if (grupo >= 0)
                    grupos[grupo].barras.Add(barra);
                else
                    grupos.Add((barra.Posicao, assinatura, new List<BarraCriada> { barra }));
            }

            var repetidas = new HashSet<ElementId>();
            foreach (var (_, _, iguais) in grupos.Where(g => g.barras.Count > 1))
            {
                double maisAlta = iguais.Max(cota);
                foreach (var barra in iguais.Where(barra => cota(barra) < maisAlta))
                    repetidas.Add(barra.Aco.Id);
            }

            return repetidas;
        }

        /// <summary>
        /// O que faz duas barras serem "a mesma" no detalhamento: o tipo (Ø: a de 12.5 do lintel nunca se confunde com a
        /// de 10), barra dupla, o comprimento reto truncado e o estado das seis dobras.
        /// </summary>
        private readonly record struct Assinatura(
            ElementId Tipo, int BarraDupla, int Comprimento, int D10A, int D10B, int D35A, int D35B, int D35AU, int D35BU)
        {
            public static Assinatura De(FamilyInstance aco)
            {
                int comprimento = aco.LookupParameter(P.ComprimentoRetoTruncado) is { } truncado ? (int)Math.Round(truncado.AsDouble()) : 0;
                return new Assinatura(
                    aco.Symbol.Id,
                    P.Inteiro(aco, P.BarraDupla),
                    comprimento,
                    P.Inteiro(aco, P.Dobra10A),
                    P.Inteiro(aco, P.Dobra10B),
                    P.Inteiro(aco, P.Dobra35A),
                    P.Inteiro(aco, P.Dobra35B),
                    P.Inteiro(aco, P.Dobra35AU),
                    P.Inteiro(aco, P.Dobra35BU));
            }
        }
    }
}
