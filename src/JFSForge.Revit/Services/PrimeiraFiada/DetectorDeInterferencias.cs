using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using JFSForge.Core.PrimeiraFiada.Completar;
using JFSForge.Core.PrimeiraFiada.Geometria;
using JFSForge.Core.PrimeiraFiada.Nos;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>
    /// Detecta lajes e patamares de escada que cruzam a faixa vertical de uma parede (D19, Completar fiadas), para a janela
    /// oferecer o tratamento (cortar o bloco ou nascer sobre a laje). As lajes (<c>OST_Floors</c>) vêm por filtro de
    /// categoria; os patamares vêm de dentro da Escada monolítica (são subelementos e não aparecem num coletor de categoria
    /// com interseção de sólido). A geometria do recorte é aplicada numa etapa separada, no Revit, a partir da escolha.
    /// </summary>
    internal static class DetectorDeInterferencias
    {
        /// <summary>Faixas coladas na base/no topo e trechos ínfimos são desprezados (arredondamento e a própria laje de base).</summary>
        private const double ToleranciaCm = 1.0;

        /// <summary>Volume mínimo da interseção (pés³) para contar como "entra na parede" (não só encosta).</summary>
        private const double VolumeMinimo = 1e-4;

        /// <summary>Interferências que cruzam a parede, ordenadas de baixo para cima. Vazio se a parede não tiver geometria.</summary>
        public static IReadOnlyList<Interferencia> Detectar(Document documento, ParedeLida parede, double alturaDaParedeCm)
        {
            var caixaParede = parede.Parede.get_BoundingBox(null);
            if (caixaParede == null)
                return Array.Empty<Interferencia>();

            var solidoDaParede = Solidos(parede.Parede).FirstOrDefault();
            var resultado = new List<Interferencia>();

            foreach (var laje in Lajes(documento, parede.Parede, caixaParede))
                Acrescentar(resultado, Avaliar(laje, TipoDeInterferencia.Laje, parede, alturaDaParedeCm));

            foreach (var patamar in PatamaresDeEscada(documento, caixaParede, solidoDaParede))
                Acrescentar(resultado, Avaliar(patamar, TipoDeInterferencia.Patamar, parede, alturaDaParedeCm));

            return resultado.OrderBy(interferencia => interferencia.BaseCm).ToList();
        }

        private static void Acrescentar(List<Interferencia> lista, Interferencia? interferencia)
        {
            if (interferencia != null)
                lista.Add(interferencia);
        }

        /// <summary>
        /// Lajes (<c>OST_Floors</c>) que de fato <b>entram</b> na parede: o filtro por caixa é só o pré-corte rápido; o
        /// <see cref="ElementIntersectsElementFilter"/> exige interseção real de sólidos, então quem só encosta na face
        /// (sem penetrar) fica de fora.
        /// </summary>
        private static IEnumerable<Element> Lajes(Document documento, Element parede, BoundingBoxXYZ caixaParede)
            => new FilteredElementCollector(documento)
                .OfCategory(BuiltInCategory.OST_Floors)
                .WhereElementIsNotElementType()
                .WherePasses(new BoundingBoxIntersectsFilter(new Outline(caixaParede.Min, caixaParede.Max)))
                .WherePasses(new ElementIntersectsElementFilter(parede));

        /// <summary>
        /// Patamares de dentro de cada Escada monolítica que entram na parede. Um <see cref="StairsLanding"/> é subelemento
        /// da escada e não passa num <see cref="ElementIntersectsElementFilter"/> de coletor; então pré-corta pela caixa e
        /// confirma a penetração por interseção booleana dos sólidos (não só encostar na face).
        /// </summary>
        private static IEnumerable<Element> PatamaresDeEscada(Document documento, BoundingBoxXYZ caixaParede, Solid? solidoDaParede)
        {
            var escadas = new FilteredElementCollector(documento).OfClass(typeof(Stairs)).Cast<Stairs>();
            foreach (var escada in escadas)
                foreach (var id in escada.GetStairsLandings())
                {
                    if (documento.GetElement(id) is not Element patamar)
                        continue;

                    var caixa = patamar.get_BoundingBox(null);
                    if (caixa == null || !CaixasSeTocam(caixaParede, caixa))
                        continue;

                    if (EntraNaParede(patamar, solidoDaParede))
                        yield return patamar;
                }
        }

        /// <summary>Verdadeiro se algum sólido do elemento intersecta o sólido da parede com volume relevante (penetra, não só encosta).</summary>
        private static bool EntraNaParede(Element elemento, Solid? solidoDaParede)
        {
            if (solidoDaParede == null)
                return false;

            foreach (var solido in Solidos(elemento))
            {
                try
                {
                    var intersecao = BooleanOperationsUtils.ExecuteBooleanOperation(solidoDaParede, solido, BooleanOperationsType.Intersect);
                    if (intersecao != null && intersecao.Volume > VolumeMinimo)
                        return true;
                }
                catch
                {
                    // Sólidos malformados do patamar: ignora este e tenta o próximo.
                }
            }

            return false;
        }

        /// <summary>Sólidos (com volume) do elemento, abrindo instâncias de geometria.</summary>
        private static IEnumerable<Solid> Solidos(Element elemento)
        {
            var geometria = elemento.get_Geometry(new Options { ComputeReferences = false, DetailLevel = ViewDetailLevel.Fine });
            if (geometria == null)
                yield break;

            foreach (var objeto in geometria)
            {
                if (objeto is Solid solido && solido.Volume > 1e-9)
                    yield return solido;
                else if (objeto is GeometryInstance instancia)
                    foreach (var interno in instancia.GetInstanceGeometry())
                        if (interno is Solid solidoInterno && solidoInterno.Volume > 1e-9)
                            yield return solidoInterno;
            }
        }

        private static bool CaixasSeTocam(BoundingBoxXYZ a, BoundingBoxXYZ b)
            => a.Min.X <= b.Max.X && a.Max.X >= b.Min.X
            && a.Min.Y <= b.Max.Y && a.Max.Y >= b.Min.Y
            && a.Min.Z <= b.Max.Z && a.Max.Z >= b.Min.Z;

        /// <summary>Converte um candidato em interferência, ou null se não cruza a faixa útil da parede.</summary>
        private static Interferencia? Avaliar(Element elemento, TipoDeInterferencia tipo, ParedeLida parede, double alturaDaParedeCm)
        {
            var caixa = elemento.get_BoundingBox(null);
            if (caixa == null)
                return null;

            // Base e topo do elemento medidos a partir da base da parede (mesma referência das fiadas).
            var baseCm = LeitorDeParedes.EmCentimetros(caixa.Min.Z) - parede.CotaDaBaseCm;
            var topoCm = LeitorDeParedes.EmCentimetros(caixa.Max.Z) - parede.CotaDaBaseCm;

            // Só o que cruza acima da base e abaixo do topo (descarta a laje de base e o que está noutro pavimento).
            if (topoCm <= ToleranciaCm || baseCm >= alturaDaParedeCm - ToleranciaCm)
                return null;

            var (inicioCm, fimCm, totalCm) = TrechoNaParede(caixa, parede.Eixo);
            var cobreCm = fimCm - inicioCm;
            if (cobreCm <= ToleranciaCm)
                return null;

            return new Interferencia(
                $"{parede.Eixo.Id}:{elemento.Id.Value}",
                tipo,
                EspessuraCm: Math.Round(topoCm - baseCm, 1),
                BaseCm: Math.Round(baseCm, 1),
                TopoCm: Math.Round(topoCm, 1),
                TrechoParcial: cobreCm < totalCm - ToleranciaCm,
                TrechoCobreCm: Math.Round(cobreCm, 1),
                TrechoTotalCm: Math.Round(totalCm, 1),
                Modo: ModoDeInterferencia.Cortar);
        }

        /// <summary>
        /// Projeta a caixa do elemento no eixo da parede e devolve (início, fim, comprimento total) em cm, medidos a partir
        /// do início do eixo e recortados ao segmento. A caixa é alinhada aos eixos do projeto; para paredes ortogonais
        /// (o caso do template) o trecho é exato. Reutilizado pelo aplicador do recorte (modo "cortar").
        /// </summary>
        public static (double inicioCm, double fimCm, double totalCm) TrechoNaParede(BoundingBoxXYZ caixa, EixoDeParede eixo)
        {
            var comprimento = eixo.ComprimentoCm;
            double EmCm(double valor) => LeitorDeParedes.EmCentimetros(valor);

            var cantos = new[]
            {
                new Vetor2(EmCm(caixa.Min.X), EmCm(caixa.Min.Y)),
                new Vetor2(EmCm(caixa.Min.X), EmCm(caixa.Max.Y)),
                new Vetor2(EmCm(caixa.Max.X), EmCm(caixa.Min.Y)),
                new Vetor2(EmCm(caixa.Max.X), EmCm(caixa.Max.Y)),
            };

            var posicoes = cantos.Select(eixo.PosicaoDe).ToList();
            var inicio = Math.Max(0, posicoes.Min());
            var fim = Math.Min(comprimento, posicoes.Max());
            return (inicio, Math.Max(inicio, fim), comprimento);
        }
    }
}
