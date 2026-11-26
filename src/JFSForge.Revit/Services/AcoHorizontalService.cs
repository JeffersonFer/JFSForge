using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using JFSForge.Revit.Commands;

namespace JFSForge.Revit.Services
{
    /// <summary>
    /// Lógica compartilhada de criação de aço horizontal, extraída do ArmadorDeParedes
    /// para ser reaproveitada por Commands que criam barras a partir de blocos
    /// selecionados ou detectados. Os métodos são cópias fiéis dos do Armador:
    /// o Armador continua com os seus próprios enquanto não for migrado.
    /// </summary>
    public static class AcoHorizontalService
    {
        public const string NomeFamiliaGrauteHorizontal = "Ø 10";
        public const string TypeCommentsBloco = "Bloco";

        // ===== Altura do bloco via H_Solid =====
        private const string ParametroHSolid = "H_Solid";
        private const double AlturaPadraoHSolidCm = 20.0;
        private const double SubtracaoHSolidCm = 1.0;
        private const double ToleranciaHSolidCm = 0.01;

        public static FamilySymbol? ObterGrauteHorizontalSymbol(Document doc)
        {
            return new FilteredElementCollector(doc)
                .OfClass(typeof(FamilySymbol))
                .OfCategory(BuiltInCategory.OST_StructuralFraming)
                .Cast<FamilySymbol>()
                .FirstOrDefault(fs => fs.Name == NomeFamiliaGrauteHorizontal);
        }

        /// <summary>
        /// Calcula o rebaixo (REBAIXOA/REBAIXOB) do aço horizontal a partir do bloco.
        /// Regra normal: menor valor entre SP_H_CANALETA, SP_H_CANALETA2, SP_H_BLOCO e (H_Solid - 1).
        /// Regra de prioridade: se H_Solid for diferente de 20 cm, o resultado é H_Solid - 1.
        /// </summary>
        public static double ObterMenorRebaixo(FamilyInstance bloco)
        {
            double h1 = bloco.LookupParameter("SP_H_CANALETA")?.AsDouble() ?? double.MaxValue;
            double h2 = bloco.LookupParameter("SP_H_CANALETA2")?.AsDouble() ?? double.MaxValue;
            double h3 = bloco.LookupParameter("SP_H_BLOCO")?.AsDouble() ?? double.MaxValue;

            Parameter? hSolid = bloco.LookupParameter(ParametroHSolid)
                ?? bloco.Symbol.LookupParameter(ParametroHSolid);

            if (hSolid == null || !hSolid.HasValue)
                return Math.Min(h1, Math.Min(h2, h3));

            double hSolidCm = UnitUtils.ConvertFromInternalUnits(hSolid.AsDouble(), UnitTypeId.Centimeters);
            double hSolidMenosUm = UnitUtils.ConvertToInternalUnits(hSolidCm - SubtracaoHSolidCm, UnitTypeId.Centimeters);

            if (Math.Abs(hSolidCm - AlturaPadraoHSolidCm) > ToleranciaHSolidCm)
                return hSolidMenosUm;

            return Math.Min(Math.Min(h1, h2), Math.Min(h3, hSolidMenosUm));
        }

        /// <summary>
        /// Seta REBAIXOA/REBAIXOB na instância já criada (dentro da transação).
        /// Loga em vez de lançar exceção caso os parâmetros não existam na família.
        /// </summary>
        public static void SetarRebaixo(FamilyInstance aco, double rebaixo, List<string> logErros, ElementId contextoParaLog)
        {
            Parameter paramA = aco.LookupParameter("REBAIXOA");
            Parameter paramB = aco.LookupParameter("REBAIXOB");

            if (paramA == null || paramB == null)
            {
                logErros.Add($"Elemento {contextoParaLog}: REBAIXOA/B não encontrado no aço criado.");
                return;
            }

            paramA.Set(rebaixo);
            paramB.Set(rebaixo);
        }

        /// <summary>
        /// Cria a instância, aplica a rotação para alinhar com a parede e seta COMPA/COMPB.
        /// Não seta dobras — isso é responsabilidade dos métodos chamadores.
        /// </summary>
        private static FamilyInstance CriarInstanciaAcoHorizontalBase(
            Document doc,
            FamilySymbol grauteHorizontalSymbol,
            XYZ vetorDirecaoExternaParede,
            XYZ pointInstance,
            double comprimentoAcoHorizontal,
            out Parameter compA,
            out Parameter compB)
        {
            FamilyInstance acoHorizontalInstance = doc.Create.NewFamilyInstance(pointInstance, grauteHorizontalSymbol, StructuralType.NonStructural);
            XYZ acoHorizontalInstanceOrigem = ((LocationPoint)acoHorizontalInstance.Location).Point;
            XYZ facingAtual = acoHorizontalInstance.FacingOrientation;

            double angulo = facingAtual.AngleTo(vetorDirecaoExternaParede);
            XYZ crossProduct = facingAtual.CrossProduct(vetorDirecaoExternaParede);
            if (crossProduct.Z < 0)
                angulo = -angulo;

            ElementTransformUtils.RotateElement(
                doc,
                acoHorizontalInstance.Id,
                Line.CreateBound(acoHorizontalInstanceOrigem, acoHorizontalInstanceOrigem + XYZ.BasisZ), angulo);

            doc.Regenerate();

            compA = acoHorizontalInstance.LookupParameter("COMPA");
            compB = acoHorizontalInstance.LookupParameter("COMPB");
            Parameter detalhamento = acoHorizontalInstance.LookupParameter("DETALHAMENTO");

            compA.Set(comprimentoAcoHorizontal / 2);
            compB.Set(comprimentoAcoHorizontal / 2);
            detalhamento.Set(1);

            return acoHorizontalInstance;
        }

        /// <summary>
        /// Aço horizontal com dobras (checa paredes perpendiculares nas pontas).
        /// </summary>
        public static FamilyInstance CriarAcoComDobras(
            Document doc,
            FamilySymbol grauteHorizontalSymbol,
            XYZ vetorDirecaoExternaParede,
            XYZ pointInstance,
            double comprimentoAcoHorizontal,
            ICollection<Wall> paredesIntersectantes)
        {
            FamilyInstance aco = CriarInstanciaAcoHorizontalBase(
                doc, grauteHorizontalSymbol, vetorDirecaoExternaParede, pointInstance, comprimentoAcoHorizontal,
                out Parameter compA, out Parameter compB);

            SetarDobras(aco, paredesIntersectantes, comprimentoAcoHorizontal, compA, compB);

            return aco;
        }

        /// <summary>
        /// Aço horizontal sem dobras.
        /// </summary>
        public static FamilyInstance CriarAcoSemDobras(
            Document doc,
            FamilySymbol grauteHorizontalSymbol,
            XYZ vetorDirecaoExternaParede,
            XYZ pointInstance,
            double comprimentoAcoHorizontal)
        {
            return CriarInstanciaAcoHorizontalBase(
                doc, grauteHorizontalSymbol, vetorDirecaoExternaParede, pointInstance, comprimentoAcoHorizontal,
                out _, out _);
        }

        public static Solid CriarSolidoFaixa(XYZ p0, XYZ p1, double espessura)
        {
            XYZ direcao = (p1 - p0).Normalize();
            XYZ perpendicular = direcao.CrossProduct(XYZ.BasisZ).Normalize();

            CurveLoop perfil = new CurveLoop();
            perfil.Append(Line.CreateBound(p0 + perpendicular * espessura, p1 + perpendicular * espessura));
            perfil.Append(Line.CreateBound(p1 + perpendicular * espessura, p1 - perpendicular * espessura));
            perfil.Append(Line.CreateBound(p1 - perpendicular * espessura, p0 - perpendicular * espessura));
            perfil.Append(Line.CreateBound(p0 - perpendicular * espessura, p0 + perpendicular * espessura));

            return GeometryCreationUtilities.CreateExtrusionGeometry(
                new List<CurveLoop> { perfil },
                XYZ.BasisZ,
                espessura * 2);
        }

        /// <summary>
        /// Blocos tocados pela faixa, filtrados por orientação paralela à direção da parede.
        /// </summary>
        public static List<FamilyInstance> ObterBlocosQueIntersectam(Document doc, Solid solidoFino, XYZ direcaoParede)
        {
            BoundingBoxXYZ bbSolido = solidoFino.GetBoundingBox();
            Transform transformSolido = bbSolido.Transform;
            XYZ cantoMin = transformSolido.OfPoint(bbSolido.Min);
            XYZ cantoMax = transformSolido.OfPoint(bbSolido.Max);

            Outline outline = new Outline(
                new XYZ(Math.Min(cantoMin.X, cantoMax.X), Math.Min(cantoMin.Y, cantoMax.Y), Math.Min(cantoMin.Z, cantoMax.Z)),
                new XYZ(Math.Max(cantoMin.X, cantoMax.X), Math.Max(cantoMin.Y, cantoMax.Y), Math.Max(cantoMin.Z, cantoMax.Z)));

            var candidatos = new FilteredElementCollector(doc)
                .OfCategory(BuiltInCategory.OST_GenericModel)
                .WhereElementIsNotElementType()
                .WherePasses(new BoundingBoxIntersectsFilter(outline))
                .WherePasses(new ElementParameterFilter(
                    new FilterStringRule(
                        new ParameterValueProvider(new ElementId(BuiltInParameter.ALL_MODEL_TYPE_COMMENTS)),
                        new FilterStringEquals(), TypeCommentsBloco)))
                .Cast<FamilyInstance>()
                .ToList();

            var filtroIntersecao = new ElementIntersectsSolidFilter(solidoFino);

            return candidatos
                .Where(fi => filtroIntersecao.PassesFilter(doc, fi.Id))
                .Where(fi =>
                {
                    XYZ blocoHandVector = fi.HandOrientation.Normalize();
                    XYZ crossProduct = blocoHandVector.CrossProduct(direcaoParede);
                    return crossProduct.IsAlmostEqualTo(XYZ.Zero);
                })
                .ToList();
        }

        /// <summary>
        /// Blocos tocados pela faixa e a soma dos comprimentos deles — a armadura nunca
        /// é cortada no meio de um bloco.
        /// </summary>
        public static (List<FamilyInstance> blocos, double comprimentoArmadura) ObterBlocosEComprimentoDaFaixa(
            Document doc, Solid faixa, XYZ direcaoParede)
        {
            List<FamilyInstance> blocos = ObterBlocosQueIntersectam(doc, faixa, direcaoParede);

            double comprimentoArmadura = blocos
                .Select(fi => new Bloco(fi))
                .Sum(b => UnitUtils.ConvertToInternalUnits(b.BlocoComprimento, UnitTypeId.Centimeters));

            return (blocos, comprimentoArmadura);
        }

        /// <summary>
        /// Ponto médio entre a borda mais à esquerda e a mais à direita dos blocos,
        /// ao longo da direção da parede. A cota Z e o deslocamento perpendicular
        /// vêm do ponto de referência.
        /// </summary>
        public static XYZ ObterCentroDosBlocos(List<FamilyInstance> blocos, XYZ direcaoAoLongoDoVao, XYZ pontoReferencia)
        {
            double minProjecao = double.MaxValue;
            double maxProjecao = double.MinValue;

            foreach (var fi in blocos)
            {
                Bloco bloco = new Bloco(fi);
                XYZ posicaoBloco = bloco.BlocoTransform.Origin;
                double comprimentoBloco = UnitUtils.ConvertToInternalUnits(bloco.BlocoComprimento, UnitTypeId.Centimeters);
                double meioComprimento = comprimentoBloco / 2;

                double projecao = (posicaoBloco - pontoReferencia).DotProduct(direcaoAoLongoDoVao);

                minProjecao = Math.Min(minProjecao, projecao - meioComprimento);
                maxProjecao = Math.Max(maxProjecao, projecao + meioComprimento);
            }

            double centroProjecao = (minProjecao + maxProjecao) / 2;

            return pontoReferencia + direcaoAoLongoDoVao * centroProjecao;
        }

        public static ICollection<Wall> GetWallsConnectedToWall(Document document, Wall targetWall)
        {
            LocationCurve targetLocation = targetWall.Location as LocationCurve;
            if (targetLocation == null) return new List<Wall>();

            Curve targetCurve = targetLocation.Curve;

            BoundingBoxXYZ bb = targetWall.get_BoundingBox(null);
            double tolerance = 0.01;

            Outline outline = new Outline(
                new XYZ(bb.Min.X - tolerance, bb.Min.Y - tolerance, bb.Min.Z - tolerance),
                new XYZ(bb.Max.X + tolerance, bb.Max.Y + tolerance, bb.Max.Z + tolerance)
            );

            BoundingBoxIntersectsFilter bbFilter = new BoundingBoxIntersectsFilter(outline);

            IList<Wall> candidatos = new FilteredElementCollector(document)
                .OfCategory(BuiltInCategory.OST_Walls)
                .WhereElementIsNotElementType()
                .WherePasses(new ExclusionFilter(new List<ElementId> { targetWall.Id }))
                .WherePasses(bbFilter)
                .Cast<Wall>()
                .ToList();

            XYZ alvoStart = targetCurve.GetEndPoint(0);
            XYZ alvoEnd = targetCurve.GetEndPoint(1);

            return candidatos
                .Where(w =>
                {
                    LocationCurve loc = w.Location as LocationCurve;
                    if (loc == null) return false;

                    Curve candidataCurve = loc.Curve;

                    XYZ candidataStart = candidataCurve.GetEndPoint(0);
                    XYZ candidataEnd = candidataCurve.GetEndPoint(1);

                    IntersectionResult projCandidataStart = targetCurve.Project(candidataStart);
                    IntersectionResult projCandidataEnd = targetCurve.Project(candidataEnd);
                    bool candidataTocaAlvo =
                        (projCandidataStart != null && projCandidataStart.Distance <= tolerance) ||
                        (projCandidataEnd != null && projCandidataEnd.Distance <= tolerance);

                    IntersectionResult projAlvoStart = candidataCurve.Project(alvoStart);
                    IntersectionResult projAlvoEnd = candidataCurve.Project(alvoEnd);
                    bool alvoTocaCandidata =
                        (projAlvoStart != null && projAlvoStart.Distance <= tolerance) ||
                        (projAlvoEnd != null && projAlvoEnd.Distance <= tolerance);

                    return candidataTocaAlvo || alvoTocaCandidata;
                })
                .ToList();
        }

        public static void SetarDobras(FamilyInstance acoHorizontalInstance,
            ICollection<Wall> paredesIntersectantes,
            double comprimentoAcoHorizontal,
            Parameter compA, Parameter compB)
        {
            var compAValue = comprimentoAcoHorizontal / 2;
            var compBValue = comprimentoAcoHorizontal / 2;
            var aumentoDeComp = UnitUtils.ConvertToInternalUnits(5, UnitTypeId.Centimeters);

            Parameter DOBRA_10_A = acoHorizontalInstance.LookupParameter("DOBRA_10_A");
            Parameter DOBRA_10_B = acoHorizontalInstance.LookupParameter("DOBRA_10_B");
            Parameter DOBRA_35_A = acoHorizontalInstance.LookupParameter("DOBRA_35_A");
            Parameter DOBRA_35_B = acoHorizontalInstance.LookupParameter("DOBRA_35_B");
            Parameter DOBRA_35_AU = acoHorizontalInstance.LookupParameter("DOBRA_35_AU");
            Parameter DOBRA_35_BU = acoHorizontalInstance.LookupParameter("DOBRA_35_BU");

            LocationPoint locationPoint = acoHorizontalInstance.Location as LocationPoint;
            XYZ origem = locationPoint.Point;

            XYZ direcaoEixo = acoHorizontalInstance.HandOrientation.Normalize();
            XYZ perpendicular = acoHorizontalInstance.FacingOrientation.Normalize();

            XYZ pontaA = origem - direcaoEixo * compAValue;
            XYZ pontaB = origem + direcaoEixo * compBValue;

            if (HaParedeNaDirecao(pontaA, perpendicular, paredesIntersectantes))
            {
                DOBRA_35_A.Set(0);
                DOBRA_35_AU.Set(1);
                DOBRA_10_A.Set(0);
                compA.Set(compAValue + aumentoDeComp);
            }
            else if (HaParedeNaDirecao(pontaA, -perpendicular, paredesIntersectantes))
            {
                DOBRA_35_A.Set(1);
                DOBRA_35_AU.Set(0);
                DOBRA_10_A.Set(0);
                compA.Set(compAValue + aumentoDeComp);
            }
            else
            {
                DOBRA_35_A.Set(0);
                DOBRA_35_AU.Set(0);
                DOBRA_10_A.Set(1);
            }

            if (HaParedeNaDirecao(pontaB, perpendicular, paredesIntersectantes))
            {
                DOBRA_35_B.Set(0);
                DOBRA_35_BU.Set(1);
                DOBRA_10_B.Set(0);
                compB.Set(compBValue + aumentoDeComp);
            }
            else if (HaParedeNaDirecao(pontaB, -perpendicular, paredesIntersectantes))
            {
                DOBRA_35_B.Set(1);
                DOBRA_35_BU.Set(0);
                DOBRA_10_B.Set(0);
                compB.Set(compBValue + aumentoDeComp);
            }
            else
            {
                DOBRA_35_B.Set(0);
                DOBRA_35_BU.Set(0);
                DOBRA_10_B.Set(1);
            }
        }

        public static bool HaParedeNaDirecao(XYZ ponta, XYZ direcao, ICollection<Wall> paredesIntersectantes)
        {
            double distanciaDobra35 = UnitUtils.ConvertToInternalUnits(35, UnitTypeId.Centimeters);
            XYZ pontoDobra = ponta + direcao * distanciaDobra35;

            foreach (var parede in paredesIntersectantes)
            {
                BoundingBoxXYZ bb = parede.get_BoundingBox(null);
                if (bb == null)
                    continue;

                Outline outline = new Outline(bb.Min, bb.Max);
                if (outline.Contains(pontoDobra, 1e-6))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Ajusta DETALHAMENTO e H_DETALHE das instâncias de aço horizontal.
        /// Camadas são as cotas Z distintas, da mais alta para a mais baixa.
        /// Duplicatas (mesma assinatura e mesma posição X/Y, só Z diferente) têm
        /// DETALHAMENTO desligado em todas as cotas abaixo da mais alta do grupo.
        /// </summary>
        public static void DetalharAcos(List<(FamilyInstance fi, XYZ posicao)> acos, double cotaZDetalhamento, double deslocamento, double toleranciaZCamada)
        {
            if (acos.Count == 0)
                return;

            double QuantizarZ(double z) => Math.Round(z / toleranciaZCamada, MidpointRounding.AwayFromZero) * toleranciaZCamada;

            double toleranciaXY = UnitUtils.ConvertToInternalUnits(0.5, UnitTypeId.Centimeters);
            var gruposPorPosicao = new List<(
                XYZ chaveXY,
                (int comprimento, int d10a, int d10b, int d35a, int d35b, int d35au, int d35bu) chaveAssinatura,
                List<(FamilyInstance fi, XYZ posicao)> itens)>();

            foreach (var aco in acos)
            {
                var assinatura = ObterAssinaturaDetalhamento(aco.fi);

                int indiceGrupo = gruposPorPosicao.FindIndex(g =>
                    g.chaveAssinatura.Equals(assinatura) &&
                    Math.Abs(g.chaveXY.X - aco.posicao.X) <= toleranciaXY &&
                    Math.Abs(g.chaveXY.Y - aco.posicao.Y) <= toleranciaXY);

                if (indiceGrupo >= 0)
                {
                    gruposPorPosicao[indiceGrupo].itens.Add(aco);
                }
                else
                {
                    gruposPorPosicao.Add((aco.posicao, assinatura, new List<(FamilyInstance fi, XYZ posicao)> { aco }));
                }
            }

            var desligados = new HashSet<ElementId>();
            foreach (var grupo in gruposPorPosicao)
            {
                if (grupo.itens.Count <= 1)
                    continue;

                double zMaximoDoGrupo = grupo.itens.Max(i => i.posicao.Z);

                foreach (var item in grupo.itens)
                {
                    if (item.posicao.Z < zMaximoDoGrupo)
                        desligados.Add(item.fi.Id);
                }
            }

            List<double> cotasZAtivas = acos
                .Where(a => !desligados.Contains(a.fi.Id))
                .Select(a => QuantizarZ(a.posicao.Z))
                .Distinct()
                .OrderByDescending(z => z)
                .ToList();

            foreach (var aco in acos)
            {
                if (desligados.Contains(aco.fi.Id))
                {
                    aco.fi.LookupParameter("DETALHAMENTO").Set(0);
                    continue;
                }

                double zQuantizado = QuantizarZ(aco.posicao.Z);
                int camada = cotasZAtivas.Count(z => z > zQuantizado + 1e-9) + 1;

                double hDetalhe = aco.posicao.Z - cotaZDetalhamento + camada * deslocamento;

                aco.fi.LookupParameter("H_DETALHE").Set(hDetalhe);
                aco.fi.LookupParameter("DETALHAMENTO").Set(1);
            }
        }

        private static (int comprimento, int d10a, int d10b, int d35a, int d35b, int d35au, int d35bu) ObterAssinaturaDetalhamento(FamilyInstance fi)
        {
            Parameter barraComprTruncado = fi.LookupParameter("BARRA_COMPR_RETO_TRUNCADO");
            int comprimento = barraComprTruncado != null ? (int)Math.Round(barraComprTruncado.AsDouble()) : 0;

            int ObterInt(string nomeParametro)
            {
                Parameter p = fi.LookupParameter(nomeParametro);
                return p != null ? p.AsInteger() : 0;
            }

            return (
                comprimento,
                ObterInt("DOBRA_10_A"),
                ObterInt("DOBRA_10_B"),
                ObterInt("DOBRA_35_A"),
                ObterInt("DOBRA_35_B"),
                ObterInt("DOBRA_35_AU"),
                ObterInt("DOBRA_35_BU"));
        }

        /// <summary>
        /// Marca SP_CANALETA = 1 nos blocos que não estão em grupo.
        /// Blocos agrupados ficam a cargo do usuário.
        /// </summary>
        public static int MarcarCanaletas(IEnumerable<FamilyInstance> blocos)
        {
            int marcados = 0;

            foreach (var bloco in blocos)
            {
                if (bloco.GroupId != ElementId.InvalidElementId)
                    continue;

                Parameter spCanaleta = bloco.LookupParameter("SP_CANALETA");

                if (spCanaleta == null || spCanaleta.AsInteger() == 1)
                    continue;

                spCanaleta.Set(1);
                marcados++;
            }

            return marcados;
        }
    }
}