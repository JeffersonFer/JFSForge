using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using JFSForge.Revit.Application;
using JFSForge.Revit.Services.ArmadorDeParedes;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// Coleta (provisória) dos exemplos de transpasse: lê as barras de aço horizontal de paredes já armadas à mão do
    /// jeito esperado (duas barras com transpasse; caso "entre barras" com dois transpasses) e grava um relatório com a
    /// geometria de cada barra ao longo do eixo da parede, os transpasses entre barras vizinhas e todos os parâmetros
    /// (instância e tipo). Serve de base para automatizar barras acima de 1200 cm no Armador.
    /// </summary>
    [Transaction(TransactionMode.ReadOnly)]
    [Regeneration(RegenerationOption.Manual)]
    public class ColetarTranspasseCommand : IExternalCommand
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            if (!ControleExpiracao.EstaValido())
            {
                TaskDialog.Show("JFS Forge - Versão Expirada", ControleExpiracao.ObterMensagemExpiracao());
                return Result.Failed;
            }

            var uidoc = commandData.Application.ActiveUIDocument;
            if (uidoc == null)
            {
                message = "Abra um projeto.";
                return Result.Failed;
            }
            var doc = uidoc.Document;

            List<Element> selecionados;
            try
            {
                selecionados = uidoc.Selection.GetElementIds().Select(doc.GetElement).Where(EhParedeOuAco).ToList();
                if (selecionados.Count == 0)
                {
                    selecionados = uidoc.Selection.PickObjects(ObjectType.Element, new ElementSelectionFilter(EhParedeOuAco),
                            "Selecione as paredes dos exemplos (ou as barras) e clique em Concluir")
                        .Select(doc.GetElement)
                        .ToList();
                }
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                return Result.Cancelled;
            }

            if (selecionados.Count == 0)
                return Result.Cancelled;

            var texto = new StringBuilder();
            texto.AppendLine($"Coleta de transpasse · {doc.Title} · {DateTime.Now:dd/MM/yyyy HH:mm}");
            texto.AppendLine("Unidades: cm. 's' = posição ao longo do eixo da parede a partir do início da curva; 'z' = altura acima da base da parede.");
            texto.AppendLine();

            var barrasSoltas = selecionados.OfType<FamilyInstance>().ToList();
            var tiposJaListados = new HashSet<ElementId>();

            foreach (var parede in selecionados.OfType<Wall>())
            {
                var barras = LimpadorDeParedes.AcosDaParede(doc, parede);
                barrasSoltas.RemoveAll(b => barras.Any(x => x.Id == b.Id));
                EscreverParede(texto, doc, parede, barras, tiposJaListados);
            }

            if (barrasSoltas.Count > 0)
            {
                texto.AppendLine("==== Barras selecionadas sem parede selecionada ====");
                foreach (var barra in barrasSoltas)
                    EscreverBarra(texto, barra, null, tiposJaListados);
            }

            var pasta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "JFSForge", "Coletas");
            Directory.CreateDirectory(pasta);
            var arquivo = Path.Combine(pasta, $"transpasse-{DateTime.Now:yyyyMMdd-HHmmss}.txt");
            File.WriteAllText(arquivo, texto.ToString(), new UTF8Encoding(false));

            try { Process.Start(new ProcessStartInfo(arquivo) { UseShellExecute = true }); }
            catch { /* abrir é só conveniência */ }

            TaskDialog.Show("JFS Forge - Coleta de transpasse", $"Relatório gravado em:\n{arquivo}");
            return Result.Succeeded;
        }

        private static bool EhParedeOuAco(Element elemento) =>
            elemento is Wall || (elemento is FamilyInstance fi && ParametrosDoAco.EhAcoHorizontal(fi));

        private static void EscreverParede(StringBuilder texto, Document doc, Wall parede, List<FamilyInstance> barras, HashSet<ElementId> tiposJaListados)
        {
            texto.AppendLine($"==== Parede {parede.Id} · {parede.Name} ====");

            if (parede.Location is not LocationCurve { Curve: Line eixo })
            {
                texto.AppendLine("  (parede sem eixo reto: só os parâmetros das barras)");
                foreach (var barra in barras)
                    EscreverBarra(texto, barra, null, tiposJaListados);
                texto.AppendLine();
                return;
            }

            var vetorDoArmador = new Parede(parede, doc).VetorDirecaoParede;
            var baseZ = parede.get_BoundingBox(null)?.Min.Z ?? eixo.GetEndPoint(0).Z;
            texto.AppendLine($"  Início {P(eixo.GetEndPoint(0))} · Fim {P(eixo.GetEndPoint(1))} · Comprimento {Cm(eixo.Length)} · Espessura {Cm(parede.Width)}");
            texto.AppendLine($"  Direção da curva {V(eixo.Direction)} · VetorDirecaoParede (Armador) {V(vetorDoArmador)} · Base z {Cm(baseZ)}");
            texto.AppendLine($"  {barras.Count} barra(s) de aço horizontal");
            texto.AppendLine();

            var lidas = barras
                .Select(barra => (barra, faixa: FaixaNoEixo(barra, eixo, baseZ)))
                .OrderBy(x => Math.Round(x.faixa.z, 1))
                .ThenBy(x => x.faixa.inicio)
                .ToList();

            foreach (var (barra, faixa) in lidas)
                EscreverBarra(texto, barra, (eixo, vetorDoArmador, faixa), tiposJaListados);

            // A geometria da família não inclui o trecho do transpasse (TRANSPASSE_A/B): a faixa "real" soma
            // COMPA/COMPB e o transpasse ligado de cada ponta (A fica do lado −Hand do ponto de inserção).
            texto.AppendLine("  -- Sequência por altura (geometria = COMPA/COMPB · real = com o transpasse ligado; sobreposição = fim da anterior − início da seguinte) --");
            foreach (var porAltura in lidas.GroupBy(x => Math.Round(x.faixa.z, 0)))
            {
                var linha = porAltura.Select(x => (x.barra, x.faixa, real: FaixaComTranspasse(x.barra, eixo))).ToList();
                texto.AppendLine($"  z ≈ {porAltura.Key.ToString("0", Inv)} cm: {linha.Count} barra(s)");
                for (int i = 0; i < linha.Count; i++)
                {
                    var (barra, faixa, real) = linha[i];
                    texto.AppendLine($"    #{barra.Id}  geometria s {N(faixa.inicio)} → {N(faixa.fim)}  · real s {N(real.inicio)} → {N(real.fim)} (extensão {N(real.fim - real.inicio)})");
                    if (i + 1 < linha.Count)
                    {
                        var seguinte = linha[i + 1];
                        texto.AppendLine($"      com #{seguinte.barra.Id}: encontro da geometria {N(faixa.fim - seguinte.faixa.inicio)} · sobreposição real {N(real.fim - seguinte.real.inicio)}");
                    }
                }
            }
            texto.AppendLine();
        }

        private static void EscreverBarra(StringBuilder texto, FamilyInstance barra, (Line eixo, XYZ vetorDoArmador, (double inicio, double fim, double z) faixa)? naParede, HashSet<ElementId> tiposJaListados)
        {
            var ponto = (barra.Location as LocationPoint)?.Point;
            texto.AppendLine($"  ---- Barra {barra.Id} · {barra.Symbol.FamilyName} : {barra.Symbol.Name}{(barra.GroupId != ElementId.InvalidElementId ? " · em grupo" : "")}");
            texto.AppendLine($"    Ponto {(ponto != null ? P(ponto) : "-")} · Hand {V(barra.HandOrientation)} · Facing {V(barra.FacingOrientation)} · Espelhada {barra.Mirrored}");

            if (naParede is var (eixo, vetor, faixa))
            {
                var sDoPonto = ponto != null ? EmCm((ponto - eixo.GetEndPoint(0)).DotProduct(eixo.Direction)) : double.NaN;
                texto.AppendLine($"    s do ponto {N(sDoPonto)} · faixa da geometria s {N(faixa.inicio)} → {N(faixa.fim)} · z {N(faixa.z)}");
                texto.AppendLine($"    Hand·direção da curva {N(barra.HandOrientation.DotProduct(eixo.Direction))} · Facing·VetorDirecaoParede {N(barra.FacingOrientation.DotProduct(vetor))}");
            }

            texto.AppendLine("    Instância:");
            EscreverParametros(texto, barra.Parameters, "      ");

            if (tiposJaListados.Add(barra.Symbol.Id))
            {
                texto.AppendLine($"    Tipo ({barra.Symbol.Name}, listado uma vez):");
                EscreverParametros(texto, barra.Symbol.Parameters, "      ");
            }
            texto.AppendLine();
        }

        private static void EscreverParametros(StringBuilder texto, ParameterSet parametros, string recuo)
        {
            foreach (var p in parametros.Cast<Parameter>().OrderBy(p => p.Definition.Name, StringComparer.OrdinalIgnoreCase))
                texto.AppendLine($"{recuo}{p.Definition.Name} = {Valor(p)}{(p.IsReadOnly ? " (só leitura)" : "")}");
        }

        private static string Valor(Parameter p)
        {
            if (!p.HasValue)
                return "(vazio)";

            switch (p.StorageType)
            {
                case StorageType.Double:
                    var cru = p.AsDouble();
                    var exibido = p.AsValueString();
                    return p.Definition.GetDataType() == SpecTypeId.Length
                        ? $"{N(EmCm(cru))} cm"
                        : $"{exibido ?? cru.ToString("0.####", Inv)} [cru {cru.ToString("0.######", Inv)}]";
                case StorageType.Integer:
                    return p.AsInteger().ToString(Inv) + (p.AsValueString() is { } s && s != p.AsInteger().ToString(Inv) ? $" ({s})" : "");
                case StorageType.String:
                    return $"\"{p.AsString()}\"";
                case StorageType.ElementId:
                    return p.AsValueString() ?? p.AsElementId().ToString();
                default:
                    return "?";
            }
        }

        /// <summary>Extensão real da barra (com dobras) ao longo do eixo da parede: projeta os vértices da geometria.</summary>
        private static (double inicio, double fim, double z) FaixaNoEixo(FamilyInstance barra, Line eixo, double baseZ)
        {
            var origem = eixo.GetEndPoint(0);
            var direcao = eixo.Direction;
            var pontos = Pontos(barra.get_Geometry(new Options { DetailLevel = ViewDetailLevel.Fine, IncludeNonVisibleObjects = false })).ToList();
            if (pontos.Count == 0 && barra.Location is LocationPoint lp)
                pontos.Add(lp.Point);

            var s = pontos.Select(p => (p - origem).DotProduct(direcao)).ToList();
            var z = (barra.Location as LocationPoint)?.Point.Z ?? pontos.Average(p => p.Z);
            return (EmCm(s.Min()), EmCm(s.Max()), EmCm(z - baseZ));
        }

        /// <summary>Faixa ao longo do eixo pelos parâmetros: COMPA (+ transpasse A) para −Hand, COMPB (+ transpasse B) para +Hand.</summary>
        private static (double inicio, double fim) FaixaComTranspasse(FamilyInstance barra, Line eixo)
        {
            if (barra.Location is not LocationPoint lp)
                return (double.NaN, double.NaN);

            double Comprimento(string nome) => barra.LookupParameter(nome)?.AsDouble() ?? 0;
            bool Ligado(string nome) => barra.LookupParameter(nome)?.AsInteger() == 1;

            var ladoA = Comprimento(ParametrosDoAco.CompA) + (Ligado(ParametrosDoAco.TranspasseA) ? Comprimento(ParametrosDoAco.TranspasseCompA) : 0);
            var ladoB = Comprimento(ParametrosDoAco.CompB) + (Ligado(ParametrosDoAco.TranspasseB) ? Comprimento(ParametrosDoAco.TranspasseCompB) : 0);
            var s = (lp.Point - eixo.GetEndPoint(0)).DotProduct(eixo.Direction);
            var sentido = barra.HandOrientation.DotProduct(eixo.Direction) >= 0 ? 1 : -1;

            var (a, b) = (s - sentido * ladoA, s + sentido * ladoB);
            return (EmCm(Math.Min(a, b)), EmCm(Math.Max(a, b)));
        }

        private static IEnumerable<XYZ> Pontos(GeometryElement? geometria)
        {
            if (geometria == null)
                yield break;

            foreach (var objeto in geometria)
            {
                switch (objeto)
                {
                    case GeometryInstance instancia:
                        foreach (var p in Pontos(instancia.GetInstanceGeometry()))
                            yield return p;
                        break;
                    case Solid solido when solido.Volume > 0:
                        foreach (Edge aresta in solido.Edges)
                            foreach (var p in aresta.Tessellate())
                                yield return p;
                        break;
                    case Curve curva:
                        foreach (var p in curva.Tessellate())
                            yield return p;
                        break;
                }
            }
        }

        private static double EmCm(double pes) => UnitUtils.ConvertFromInternalUnits(pes, UnitTypeId.Centimeters);
        private static string N(double cm) => double.IsNaN(cm) ? "-" : cm.ToString("0.##", Inv);
        private static string Cm(double pes) => $"{N(EmCm(pes))} cm";
        private static string P(XYZ p) => $"({N(EmCm(p.X))}; {N(EmCm(p.Y))}; {N(EmCm(p.Z))})";
        private static string V(XYZ v) => $"({v.X.ToString("0.###", Inv)}; {v.Y.ToString("0.###", Inv)}; {v.Z.ToString("0.###", Inv)})";
    }
}
