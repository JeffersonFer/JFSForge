using Autodesk.Revit.DB;
using JFSForge.Core.PrimeiraFiada.Nos;
using JFSForge.Revit.Services.PrimeiraFiada;

namespace JFSForge.Revit.Services.ArmadorDeParedes
{
    /// <summary>Posição da parede na planta do pavimento dela.</summary>
    internal enum PosicaoDaParede { Externa, Interna, Indefinida }

    /// <summary>Quais paredes do pavimento formam o perímetro de que se tiram as externas.</summary>
    internal enum BaseDoPerimetro
    {
        /// <summary>Todas as paredes do pavimento (com o comentário), de qualquer altura. Padrão.</summary>
        TodasAsParedes,

        /// <summary>Só as paredes da mesma altura que a parede classificada.</summary>
        MesmaAltura,
    }

    /// <summary>
    /// Diz se cada parede escolhida está no perímetro externo do pavimento. O perímetro sai das paredes do pavimento
    /// com o comentário de tipo do Armador (não só das escolhidas): escolher só paredes internas não as torna externas.
    /// </summary>
    /// <remarks>
    /// Pavimento de uma parede = paredes cuja altura cruza a faixa de 10 cm acima da base dela até 10 cm abaixo do
    /// topo. Uma faixa, e não uma cota só: paredes do mesmo pavimento com outra altura ou com a base deslocada (degrau,
    /// rebaixo) entram; as dos pavimentos de baixo e de cima, que só encostam na base ou no topo, não.
    /// </remarks>
    internal static class ClassificadorDePerimetro
    {
        /// <summary>Folga da faixa do pavimento em relação à base e ao topo das paredes classificadas.</summary>
        private const double FolgaDaFaixaCm = 10;

        public static Dictionary<ElementId, PosicaoDaParede> Classificar(
            Document doc, IReadOnlyList<Wall> escolhidas, Func<Wall, bool> ehParedeDoArmador, BaseDoPerimetro baseDoPerimetro)
        {
            var resultado = escolhidas.ToDictionary(parede => parede.Id, _ => PosicaoDaParede.Indefinida);
            var tolerancias = RepositorioDeConfiguracao.Carregar(doc).Configuracao.Tolerancias;
            var mesmaAltura = baseDoPerimetro == BaseDoPerimetro.MesmaAltura;

            var todas = new FilteredElementCollector(doc)
                .OfCategory(BuiltInCategory.OST_Walls)
                .WhereElementIsNotElementType()
                .OfType<Wall>()
                .Where(ehParedeDoArmador)
                .Select(parede => (parede, caixa: parede.get_BoundingBox(null)))
                .Where(item => item.caixa != null)
                .ToList();

            double AlturaCm(Wall parede) => Math.Round(ArmadorDeParedesMotor.AlturaDaParedeCm(parede));

            // Um grupo por cota de base (arredondada a 1 cm), e por altura se o perímetro é só da mesma altura.
            var grupos = escolhidas.GroupBy(parede => (
                baseCm: Math.Round(LeitorDeParedes.EmCentimetros(ArmadorDeParedesMotor.BaseDaParede(parede))),
                alturaCm: mesmaAltura ? AlturaCm(parede) : 0));

            foreach (var grupo in grupos)
            {
                var menorAltura = grupo.Min(AlturaCm);
                var inicioDaFaixa = LeitorDeParedes.EmUnidadesInternas(grupo.Key.baseCm + FolgaDaFaixaCm);
                var fimDaFaixa = LeitorDeParedes.EmUnidadesInternas(grupo.Key.baseCm + Math.Max(FolgaDaFaixaCm, menorAltura - FolgaDaFaixaCm));

                var doPavimento = todas
                    .Where(item => item.caixa.Min.Z <= fimDaFaixa && item.caixa.Max.Z >= inicioDaFaixa)
                    .Where(item => !mesmaAltura || AlturaCm(item.parede) == grupo.Key.alturaCm)
                    .Select(item => item.parede);

                var avisos = new List<string>();
                var eixos = doPavimento.Select(parede => LeitorDeParedes.Ler(parede, avisos)?.Eixo).OfType<EixoDeParede>().ToList();
                if (eixos.Count == 0)
                    continue;

                var externas = DetectorDePerimetro.ParedesExternas(MontadorDeGrafo.Montar(eixos, tolerancias));
                var lidas = eixos.Select(eixo => eixo.Id).ToHashSet();

                foreach (var parede in grupo)
                {
                    var id = LeitorDeParedes.IdDoEixo(parede);
                    if (lidas.Contains(id))
                        resultado[parede.Id] = externas.Contains(id) ? PosicaoDaParede.Externa : PosicaoDaParede.Interna;
                }
            }

            return resultado;
        }

        /// <summary>Valor que a janela manda ("todasAsParedes" | "mesmaAltura"); qualquer outro = todas as paredes.</summary>
        public static BaseDoPerimetro Ler(string? valor) =>
            valor == "mesmaAltura" ? BaseDoPerimetro.MesmaAltura : BaseDoPerimetro.TodasAsParedes;
    }
}
