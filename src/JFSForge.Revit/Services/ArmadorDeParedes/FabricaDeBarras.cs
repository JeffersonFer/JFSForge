using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using JFSForge.Core.ArmadorDeParedes;
using static JFSForge.Revit.Services.Unidades;
using P = JFSForge.Revit.Services.ArmadorDeParedes.ParametrosDoAco;

namespace JFSForge.Revit.Services.ArmadorDeParedes
{
    /// <summary>
    /// Trecho de aço horizontal calculado pelo motor (cinta, verga, contraverga ou lintel), em unidades do Revit.
    /// </summary>
    /// <param name="Centro">Meio do trecho, na cota da barra.</param>
    /// <param name="Comprimento">O que o aço cobre, sem dobras nem transpasses.</param>
    /// <param name="ParedesDasDobras">Paredes encontradas nas pontas (dobra de encontro); null = sem dobras (vergas).</param>
    internal sealed record TrechoDeAco(
        FamilySymbol Simbolo, XYZ VetorDirecaoExterna, XYZ Centro, double Comprimento,
        ICollection<Wall>? ParedesDasDobras, double Rebaixo, bool Lintel);

    /// <summary>Barra criada, com a posição usada no detalhamento e se o H_DETALHE desencontra (barras ímpares de uma emenda).</summary>
    internal readonly record struct BarraCriada(FamilyInstance Aco, XYZ Posicao, bool Desencontrada);

    /// <summary>
    /// Cria o aço de um trecho: instancia e alinha a família, resolve as dobras de encontro, divide em barras com
    /// transpasse acima do comprimento máximo (<see cref="DivisorDeBarras"/>), põe o ponto de inserção no meio de cada
    /// barra (comprimento A = B) e marca rebaixo e barra dupla. Roda dentro da transação do motor.
    /// </summary>
    internal sealed class FabricaDeBarras
    {
        /// <summary>Folga para a maior dobra possível: abaixo do máximo com ela, nem precisa ler as dobras.</summary>
        private const double DobraMaximaCm = 100;

        /// <summary>Até onde, a partir da ponta, procurar a parede encontrada (o alcance da dobra de encontro).</summary>
        private const double AlcanceDaDobraDeEncontroCm = 35;

        /// <summary>Folga no comprimento máximo antes de avisar que a barra passou dele.</summary>
        private const double ToleranciaDoMaximoCm = 0.5;

        private readonly Document _doc;
        private readonly RegrasDoArmador _regras;

        public FabricaDeBarras(Document doc, RegrasDoArmador regras)
        {
            _doc = doc;
            _regras = regras;
        }

        /// <summary>
        /// As barras do trecho, da ponta A (−Hand) para a B. A barra inteira é criada primeiro no centro do trecho
        /// para resolver as dobras das pontas; depois ela vira a primeira barra e as outras (se houver emenda) são novas.
        /// </summary>
        public List<BarraCriada> Criar(TrechoDeAco trecho, ResultadoDoCaso resultado)
        {
            var inteira = Instanciar(trecho, trecho.Centro);
            var (encontroA, encontroB) = trecho.ParedesDasDobras != null
                ? (DobrarPonta(inteira, Ponta.A, trecho), DobrarPonta(inteira, Ponta.B, trecho))
                : (false, false);

            var eixo = inteira.HandOrientation.Normalize();
            var inicio = trecho.Centro - eixo * (trecho.Comprimento / 2);
            double comprimentoCm = EmCm(trecho.Comprimento);
            double transpasseCm = _regras.TranspasseCm(trecho.Simbolo.Name);

            var (pontaA, pontaB) = PontasLivres(inteira, comprimentoCm, encontroA, encontroB);
            var barras = Dividir(trecho, comprimentoCm, pontaA, pontaB, transpasseCm, inteira, resultado);

            // A ponta B da última barra é a ponta B do trecho: guarda as dobras resolvidas para ela.
            var dobrasDaPontaB = P.DobrasB.Select(nome => (nome, valor: P.Inteiro(inteira, nome))).ToList();

            var criadas = new List<BarraCriada>(barras.Count);
            foreach (var barra in barras)
            {
                var ponto = inicio + eixo * Cm(barra.PontoCm);
                FamilyInstance aco;
                if (barra.Indice == 0)
                {
                    aco = inteira;
                    ElementTransformUtils.MoveElement(_doc, aco.Id, ponto - trecho.Centro);
                }
                else
                {
                    aco = Instanciar(trecho, ponto);
                }

                P.Definir(aco, P.CompA, Cm(barra.CompACm));
                P.Definir(aco, P.CompB, Cm(barra.CompBCm));
                DefinirTranspasse(aco, Ponta.A, barra.TranspasseA, Cm(transpasseCm));
                DefinirTranspasse(aco, Ponta.B, barra.TranspasseB, Cm(transpasseCm));
                if (barra.Indice > 0 && !barra.TranspasseB)
                    foreach (var (nome, valor) in dobrasDaPontaB)
                        P.Definir(aco, nome, valor);

                MarcarRebaixo(aco, trecho.Rebaixo, resultado);
                if (trecho.Lintel)
                    MarcarBarraDupla(aco, resultado);

                // Posição na cota do trecho: é a chave das barras repetidas no detalhamento.
                criadas.Add(new BarraCriada(aco, new XYZ(ponto.X, ponto.Y, trecho.Centro.Z), Desencontrada: barra.Indice % 2 == 1));
            }

            resultado.Emendas += barras.Count - 1;
            return criadas;
        }

        private enum Ponta { A, B }

        /// <summary>Instância alinhada à parede (Facing = vetor externo) com o comprimento do trecho dividido ao meio.</summary>
        private FamilyInstance Instanciar(TrechoDeAco trecho, XYZ ponto)
        {
            var aco = _doc.Create.NewFamilyInstance(ponto, trecho.Simbolo, StructuralType.NonStructural);

            // AngleTo é sempre positivo; o produto vetorial dá o sentido da rotação.
            var facing = aco.FacingOrientation;
            double angulo = facing.AngleTo(trecho.VetorDirecaoExterna);
            if (facing.CrossProduct(trecho.VetorDirecaoExterna).Z < 0)
                angulo = -angulo;
            ElementTransformUtils.RotateElement(_doc, aco.Id, Line.CreateBound(ponto, ponto + XYZ.BasisZ), angulo);

            _doc.Regenerate(); // HandOrientation/FacingOrientation só valem depois de regenerar

            P.Definir(aco, P.CompA, trecho.Comprimento / 2);
            P.Definir(aco, P.CompB, trecho.Comprimento / 2);
            P.Definir(aco, P.Detalhamento, 1); // o DetalhadorDeBarras decide depois
            return aco;
        }

        /// <summary>
        /// Dobra da ponta: de encontro (35, para o lado da parede encontrada, com o acréscimo no COMP) ou de 10. Cinta de
        /// lintel: sempre a de 10, com o acréscimo no encontro (o reto fica igual ao de uma cinta comum).
        /// </summary>
        /// <returns>True se a ponta encontrou outra parede.</returns>
        private bool DobrarPonta(FamilyInstance aco, Ponta ponta, TrechoDeAco trecho)
        {
            var (dobra10, dobra35, dobra35U, comp) = ponta == Ponta.A
                ? (P.Dobra10A, P.Dobra35A, P.Dobra35AU, P.CompA)
                : (P.Dobra10B, P.Dobra35B, P.Dobra35BU, P.CompB);

            var origem = ((LocationPoint)aco.Location).Point;
            var eixo = aco.HandOrientation.Normalize();
            var perpendicular = aco.FacingOrientation.Normalize();
            var extremo = origem + eixo * (ponta == Ponta.A ? -1 : 1) * (trecho.Comprimento / 2);

            bool paraFora = HaParedeNaDirecao(extremo, perpendicular, trecho.ParedesDasDobras!);
            bool paraDentro = !paraFora && HaParedeNaDirecao(extremo, -perpendicular, trecho.ParedesDasDobras!);

            // Cinta de lintel não troca a dobra de 10 pela de 35: no encontro só soma o acréscimo (o reto fica o mesmo de
            // uma cinta comum).
            bool dobra35DeEncontro = !trecho.Lintel;
            P.Definir(aco, dobra35U, dobra35DeEncontro && paraFora ? 1 : 0);
            P.Definir(aco, dobra35, dobra35DeEncontro && paraDentro ? 1 : 0);
            P.Definir(aco, dobra10, trecho.Lintel || (!paraFora && !paraDentro) ? 1 : 0);

            if (!paraFora && !paraDentro)
                return false;

            P.Definir(aco, comp, trecho.Comprimento / 2 + Cm(_regras.AcrescimoNaDobraCm));
            return true;
        }

        private static bool HaParedeNaDirecao(XYZ ponta, XYZ direcao, ICollection<Wall> paredes)
        {
            var pontoDaDobra = ponta + direcao * Cm(AlcanceDaDobraDeEncontroCm);
            return paredes
                .Select(parede => parede.get_BoundingBox(null))
                .Any(caixa => caixa != null && new Outline(caixa.Min, caixa.Max).Contains(pontoDaDobra, 1e-6));
        }

        /// <summary>
        /// O que cada ponta soma além do trecho. O acréscimo vem da regra (não é lido de volta da família); as dobras
        /// são fórmulas da família e só são lidas (com um regenerate) se o trecho pode passar do máximo.
        /// </summary>
        private (PontaLivre a, PontaLivre b) PontasLivres(FamilyInstance aco, double comprimentoCm, bool encontroA, bool encontroB)
        {
            double acrescimoA = encontroA ? _regras.AcrescimoNaDobraCm : 0;
            double acrescimoB = encontroB ? _regras.AcrescimoNaDobraCm : 0;
            double cobrimentoA = P.ComprimentoCm(aco, P.CobrimentoA);
            double cobrimentoB = P.ComprimentoCm(aco, P.CobrimentoB);

            double dobraA = 0, dobraB = 0;
            if (comprimentoCm + acrescimoA + acrescimoB - cobrimentoA - cobrimentoB + 2 * DobraMaximaCm > _regras.ComprimentoMaximoCm)
            {
                _doc.Regenerate();
                dobraA = P.ComprimentoCm(aco, P.DobraA);
                dobraB = P.ComprimentoCm(aco, P.DobraB);
            }

            return (new PontaLivre(acrescimoA, cobrimentoA, dobraA), new PontaLivre(acrescimoB, cobrimentoB, dobraB));
        }

        /// <summary>Divide o trecho; sem os parâmetros de transpasse na família, fica uma barra só (com aviso).</summary>
        private IReadOnlyList<BarraDoTrecho> Dividir(
            TrechoDeAco trecho, double comprimentoCm, PontaLivre pontaA, PontaLivre pontaB, double transpasseCm,
            FamilyInstance aco, ResultadoDoCaso resultado)
        {
            var barras = DivisorDeBarras.Dividir(comprimentoCm, pontaA, pontaB, transpasseCm, _regras.ComprimentoMaximoCm, _regras.ComprimentoMinimoDaEmendaCm);
            double semEmenda = DivisorDeBarras.ComprimentoSemEmenda(comprimentoCm, pontaA, pontaB);

            if (barras.Count > 1 && aco.LookupParameter(P.TranspasseA) == null)
            {
                resultado.Erros.Add($"O aço \"{trecho.Simbolo.Name}\" não tem os parâmetros de transpasse ({P.TranspasseA}/{P.TranspasseB}): " +
                    $"barra de {semEmenda:0} cm ficou sem emenda.");
                return DivisorDeBarras.Dividir(comprimentoCm, pontaA, pontaB, 0, double.MaxValue, 0);
            }

            if (barras.Count == 1 && semEmenda > _regras.ComprimentoMaximoCm + ToleranciaDoMaximoCm)
                resultado.Erros.Add($"Barra de {semEmenda:0} cm acima do máximo e sem como emendar " +
                    $"(transpasse de {transpasseCm:0} cm para o máximo de {_regras.ComprimentoMaximoCm:0} cm).");

            return barras;
        }

        /// <summary>Ponta com transpasse: sem dobra, TRANSPASSE ligado com o comprimento. Sem transpasse: TRANSPASSE desligado.</summary>
        private static void DefinirTranspasse(FamilyInstance aco, Ponta ponta, bool ligado, double comprimento)
        {
            var (transpasse, comprimentoDoTranspasse, dobras) = ponta == Ponta.A
                ? (P.TranspasseA, P.TranspasseCompA, P.DobrasA)
                : (P.TranspasseB, P.TranspasseCompB, P.DobrasB);

            P.Definir(aco, transpasse, ligado ? 1 : 0);
            if (!ligado)
                return;

            foreach (var dobra in dobras)
                P.Definir(aco, dobra, 0);
            P.Definir(aco, comprimentoDoTranspasse, comprimento);
        }

        private static void MarcarRebaixo(FamilyInstance aco, double rebaixo, ResultadoDoCaso resultado)
        {
            if (aco.LookupParameter(P.RebaixoA) == null || aco.LookupParameter(P.RebaixoB) == null)
            {
                AvisarUmaVez(resultado, $"O aço \"{aco.Symbol.Name}\" não tem {P.RebaixoA}/{P.RebaixoB}: barras sem rebaixo.");
                return;
            }

            P.Definir(aco, P.RebaixoA, rebaixo);
            P.Definir(aco, P.RebaixoB, rebaixo);
        }

        private void MarcarBarraDupla(FamilyInstance aco, ResultadoDoCaso resultado)
        {
            if (aco.LookupParameter(P.BarraDupla) is { IsReadOnly: false } barraDupla)
                barraDupla.Set(_regras.LintelComBarraDupla ? 1 : 0);
            else if (_regras.LintelComBarraDupla)
                AvisarUmaVez(resultado, $"O aço do lintel não tem o parâmetro de instância \"{P.BarraDupla}\": lintéis sem barra dupla.");
        }

        private static void AvisarUmaVez(ResultadoDoCaso resultado, string aviso)
        {
            if (!resultado.Erros.Contains(aviso))
                resultado.Erros.Add(aviso);
        }
    }
}
