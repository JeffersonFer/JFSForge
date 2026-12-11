using Autodesk.Revit.DB;
using JFSForge.Revit.Services.Elevacoes;
using JFSForge.Core.PrimeiraFiada.Nos;
using JFSForge.Revit.Commands;
using static JFSForge.Revit.Services.Unidades;

namespace JFSForge.Revit.Services.ArmadorDeParedes
{
    /// <summary>
    /// Cálculo e criação do aço horizontal de cintas, vergas e contravergas de um caso (antes era o corpo do comando
    /// ArmadorDeParedes). As cotas do caso são medidas da base de cada parede, então o mesmo caso arma paredes de
    /// pavimentos diferentes. Uma transação por caso.
    /// </summary>
    internal sealed class ArmadorDeParedesMotor
    {
        // ===== Altura do bloco via H_Solid =====
        private const string ParametroHSolid = "H_Solid";
        private const double AlturaPadraoHSolidCm = 20.0;   // H_Solid diferente disso tem prioridade
        private const double SubtracaoHSolidCm = 1.0;       // valor subtraído de H_Solid
        private const double ToleranciaHSolidCm = 0.01;     // folga na comparação com 20

        /// <summary>Distância da contraverga abaixo do peitoril (geometria da família).</summary>
        private const double ContravergaAbaixoDoPeitorilCm = 19;

        private readonly Document _doc;
        private readonly RegrasDoArmador _regras;
        private readonly FabricaDeBarras _fabrica;
        private readonly double _toleranciaZ = Cm(0.5);

        private enum TipoDeVerga { Verga, Contraverga }

        // Dado leve produzido na fase de leitura (fora da transação) e consumido na fase de escrita (dentro da transação).
        private readonly record struct InstrucaoAcoHorizontal(Parede Parede, XYZ VetorDirecaoExterna, XYZ Posicao, double Comprimento, ICollection<Wall> ParedesIntersectantes, double Rebaixo, bool Lintel);

        // Dado leve para vergas/contravergas — sem dobras, sem paredes intersectantes.
        private readonly record struct InstrucaoVerga(Parede Parede, TipoDeVerga Tipo, XYZ VetorDirecaoExterna, XYZ Posicao, double Comprimento, double Rebaixo, bool Lintel);

        public ArmadorDeParedesMotor(Document doc, RegrasDoArmador regras)
        {
            _doc = doc;
            _regras = regras;
            _fabrica = new FabricaDeBarras(doc, regras);
        }


        /// <summary>Cota da base da parede (pés): referência das cotas do caso.</summary>
        public static double BaseDaParede(Wall parede) => parede.get_BoundingBox(null)?.Min.Z ?? 0;

        /// <summary>Altura da parede (cm), da base ao topo.</summary>
        public static double AlturaDaParedeCm(Wall parede)
        {
            var caixa = parede.get_BoundingBox(null);
            return caixa == null ? 0 : EmCm(caixa.Max.Z - caixa.Min.Z);
        }

        public static FamilySymbol? ObterTipoDoAco(Document doc, string nome) => new FilteredElementCollector(doc)
            .OfClass(typeof(FamilySymbol))
            .OfCategory(BuiltInCategory.OST_StructuralFraming)
            .Cast<FamilySymbol>()
            .FirstOrDefault(fs => fs.Name == nome);

        private double Quantizar(double z) => Math.Round(z / _toleranciaZ, MidpointRounding.AwayFromZero) * _toleranciaZ;

        /// <param name="simboloDoLintel">Aço das portas/janelas lintel; null = o tipo não existe (lintel vira verga comum, com aviso).</param>
        /// <param name="faixasParciais">
        /// Faixas externas das paredes só em parte no perímetro (<see cref="ClassificadorDePerimetro.FaixasParciais"/>):
        /// as cintas do caso marcadas (<see cref="CasoDoArmador.CintasSoNoTrechoExternoCm"/>) ficam só nelas nessas
        /// paredes. O lintel não é recortado. Null ou sem a parede = parede inteira.
        /// </param>
        public ResultadoDoCaso Armar(CasoDoArmador caso, FamilySymbol grauteHorizontalSymbol, FamilySymbol? simboloDoLintel,
            IReadOnlyDictionary<ElementId, IReadOnlyList<FaixaExterna>>? faixasParciais = null)
        {
            var resultado = new ResultadoDoCaso(caso.Id);
            var erros = resultado.Erros;
            var lintelSemTipoAvisado = false;

            var paredes = caso.Paredes
                .Select(id => _doc.GetElement(id) as Wall)
                .Where(parede => parede != null && parede.Location is LocationCurve)
                .Select(parede => new Parede(parede!, _doc))
                .ToList();

            if (paredes.Count < caso.Paredes.Count)
                erros.Add($"{caso.Paredes.Count - paredes.Count} parede(s) do caso não existem mais no modelo.");

            // ============================================================
            // FASE 1 — LEITURA E CÁLCULO GEOMÉTRICO (fora da transação)
            // Processa parede por parede. Toda geometria pesada (Solid, GeometryElement)
            // criada para uma parede é disposada antes de seguir para a próxima, para
            // manter o pico de memória controlado em projetos com 100+ paredes.
            // Só dados leves (XYZ, double) sobrevivem para a Fase 2.
            // ============================================================
            var instrucoes = new List<InstrucaoAcoHorizontal>();
            var instrucoesVergas = new List<InstrucaoVerga>();
            var cotaDoDetalhamentoPorParede = new Dictionary<ElementId, double>();
            double espessura = Cm(1);
            double deslocamentoVerticalCinta = Cm(1);
            double extensaoContraverga = Cm(_regras.ExtensaoContravergaCm);
            double contravergaAbaixoDoPeitoril = Cm(ContravergaAbaixoDoPeitorilCm);
            var todosBlocosQueIntersectamCintas = new List<FamilyInstance>();

            foreach (var parede in paredes)
            {
                // Cotas do caso → cotas absolutas desta parede.
                double baseDaParede = BaseDaParede(parede.WallElement);
                var chavesDasCintas = new HashSet<double>(caso.CintasCm.Select(cota => Quantizar(baseDaParede + Cm(cota))));
                var cintasSoNoTrechoExterno = new HashSet<double>(caso.CintasSoNoTrechoExternoCm.Select(cota => Quantizar(baseDaParede + Cm(cota))));
                cotaDoDetalhamentoPorParede[parede.Id] = baseDaParede + Cm(caso.ReferenciaCm);

                //Dados da parede
                var vetorDirecaoExternaParede = parede.WallElement.Orientation;
                var curvaDaParede = ((LocationCurve)parede.WallElement.Location).Curve;
                var p0 = curvaDaParede.GetEndPoint(0);
                var p1 = curvaDaParede.GetEndPoint(1);

                // Calculado uma única vez por parede — reaproveitado por todas as cintas/instruções dela
                ICollection<Wall> paredesConectadas = GetWallsConnectedToWall(_doc, parede.WallElement);

                // Sólidos de aberturas (portas/janelas) desta parede.
                List<(Solid solido, GeometryElement? geometriaOrigem)> aberturasData = parede.Portas
                    .Concat(parede.Janelas)
                    .Select(fi => ObterSolidoDeAberturas(fi))
                    .Where(a => a.solido != null)
                    .ToList();

                List<Solid> solidsAberturas = aberturasData.Select(a => a.solido).ToList();
                //Retorna null se não houver aberturas, caso contrário retorna um sólido unificado de todas as aberturas.
                Solid? solidoUnido = UnirSolidos(solidsAberturas);

                // Lintéis desta parede (Modelo do tipo = regra). Sem o tipo de aço do lintel no projeto, viram verga comum.
                var linteis = new HashSet<ElementId>(Aberturas(parede).Select(a => a.abertura).Where(EhLintel).Select(a => a.Id));
                if (linteis.Count > 0 && simboloDoLintel == null)
                {
                    if (!lintelSemTipoAvisado)
                        erros.Add($"O tipo de aço do lintel \"{_regras.NomeDoTipoDoAcoLintel}\" não existe no projeto: lintéis armados como verga comum.");
                    lintelSemTipoAvisado = true;
                    linteis.Clear();
                }

                // Lintel como cinta: a cota dos blocos logo acima da abertura vira uma cinta desta parede, com o aço do
                // lintel. Vergas de outras aberturas nessa cota são puladas (a cinta cobre), como em qualquer cinta.
                var cotasDeLintel = new HashSet<double>();
                if (_regras.LintelComoCinta)
                {
                    foreach (var (abertura, ehPorta) in Aberturas(parede).Where(a => linteis.Contains(a.abertura.Id)))
                    {
                        var cota = CotaDoLintel(abertura, ehPorta, parede, espessura);
                        if (cota != null)
                            cotasDeLintel.Add(cota.Value);
                    }
                    chavesDasCintas.UnionWith(cotasDeLintel);
                }

                // Só o trecho externo: as faixas da parede (pés ao longo da linha de localização, de p0) e que cintas
                // são recortadas nelas (as marcadas no caso). A ponta no meio da parede fica no nó: a barra se comporta
                // como num L. O lintel como cinta é reforço da abertura: vai sempre na parede inteira.
                var faixasExternas = FaixasAoLongoDaParede(faixasParciais, parede.Id, p0, p1);
                bool Recortada(double cotaDaCinta) => faixasExternas != null &&
                    !cotasDeLintel.Contains(cotaDaCinta) && cintasSoNoTrechoExterno.Contains(cotaDaCinta);

                // Na divisa a barra recortada dobra nas paredes do nó (do grafo): a busca por linha de localização não
                // acha um encontro em T no meio da parede quando ela é desenhada pela face.
                var paredesDasDobrasRecortadas = faixasExternas == null
                    ? paredesConectadas
                    : paredesConectadas.Concat(ParedesNasDivisas(faixasParciais!, parede.Id)).GroupBy(w => w.Id).Select(g => g.First()).ToList();

                var direcaoDaParede = (p1 - p0).Normalize();
                double PosicaoNaParede(XYZ ponto) => (ponto - p0).DotProduct(direcaoDaParede);

                //Armar cintas
                foreach (var (coordenadaZdasCinta, inicioDaCinta, fimDaCinta, paredesDasDobras) in chavesDasCintas.SelectMany(cota => Recortada(cota)
                    ? faixasExternas!.Select(faixa => (cota, p0 + direcaoDaParede * faixa.inicio, p0 + direcaoDaParede * faixa.fim, paredesDasDobrasRecortadas))
                    : new[] { (cota, p0, p1, paredesConectadas) }))
                {
                    XYZ p0Cinta = new XYZ(inicioDaCinta.X, inicioDaCinta.Y, coordenadaZdasCinta + deslocamentoVerticalCinta);
                    XYZ p1Cinta = new XYZ(fimDaCinta.X, fimDaCinta.Y, coordenadaZdasCinta + deslocamentoVerticalCinta);

                    Solid linhaComoSolido = CriarSolidoFaixa(p0Cinta, p1Cinta, espessura);

                    try
                    {
                        var centrosEComprimentos = ObterCentrosEComprimentos(linhaComoSolido, solidoUnido);

                        // Coleta de blocos depende só da cinta (linhaComoSolido) — chamado uma única vez,
                        // reaproveitado tanto para o cálculo do REBAIXOA/B quanto para SP_CANALETA na Fase 2.
                        List<FamilyInstance> blocosDestaCinta = ObterBlocosQueIntersectam(_doc, linhaComoSolido, parede.VetorDirecaoParede);
                        double rebaixo = blocosDestaCinta.Count > 0 ? ObterMenorRebaixo(blocosDestaCinta[0]) : 0;

                        foreach (var centroEComprimento in centrosEComprimentos)
                        {
                            XYZ posicao = new XYZ(
                                centroEComprimento.centro.X,
                                centroEComprimento.centro.Y,
                                centroEComprimento.centro.Z - deslocamentoVerticalCinta);

                            double comprimentoTruncadoCm = Cm(Math.Floor(EmCm(centroEComprimento.comprimento)));

                            // Cinta de lintel: o encontro soma o acréscimo como numa cinta comum, mas a barra não dobra (FabricaDeBarras).
                            instrucoes.Add(new InstrucaoAcoHorizontal(parede, vetorDirecaoExternaParede, posicao, comprimentoTruncadoCm, paredesDasDobras, rebaixo, cotasDeLintel.Contains(coordenadaZdasCinta)));
                        }

                        todosBlocosQueIntersectamCintas.AddRange(blocosDestaCinta);
                    }
                    catch (Exception ex)
                    {
                        erros.Add($"{NomesDasParedes.De(_doc, parede.WallElement.Id)}, cinta a {EmCm(coordenadaZdasCinta - baseDaParede):0.#} cm: {ex.Message}");
                    }
                    finally
                    {
                        linhaComoSolido.Dispose();
                    }
                }

                Solid? solidoQueVeioCru = aberturasData.Count == 1 ? aberturasData[0].solido : null;
                bool solidoUnidoEhReferenciaCrua = ReferenceEquals(solidoUnido, solidoQueVeioCru);

                solidoUnido?.Dispose();

                foreach (var abertura in aberturasData)
                {
                    bool ehAOrigemDoSolidoCru = solidoUnidoEhReferenciaCrua && ReferenceEquals(abertura.solido, solidoQueVeioCru);
                    if (!ehAOrigemDoSolidoCru)
                    {
                        abertura.geometriaOrigem?.Dispose();
                    }
                }

                // ============================================================
                // VERGAS E CONTRAVERGAS — por porta/janela desta parede, conforme as opções do caso.
                // Se nenhum bloco for encontrado na faixa, a abertura é ignorada
                // (sem instância de aço criada, sem SP_CANALETA alterado).
                // ============================================================

                // Cintas que passam sobre o vão: num trecho interno, as recortadas não estão lá e não pulam a verga.
                HashSet<double> CintasNoVao(XYZ centroDoVao)
                {
                    if (faixasExternas == null)
                        return chavesDasCintas;

                    double posicao = PosicaoNaParede(centroDoVao);
                    return faixasExternas.Any(faixa => posicao >= faixa.inicio && posicao <= faixa.fim)
                        ? chavesDasCintas
                        : chavesDasCintas.Where(cota => !Recortada(cota)).ToHashSet();
                }

                foreach (var (abertura, ehPorta) in Aberturas(parede))
                {
                    // Lintel: sempre armado (é modelado de propósito), com o aço do lintel. Como cinta, a barra já
                    // saiu no laço das cintas (cota em chavesDasCintas); aqui fica só o modo "só o vão".
                    bool lintel = linteis.Contains(abertura.Id);
                    bool armarVerga = lintel ? !_regras.LintelComoCinta : ehPorta ? caso.VergasEmPortas : caso.VergasEmJanelas;

                    if (armarVerga)
                    {
                        var (faixaVerga, centroVao) = FaixaDaVerga(abertura, ehPorta, espessura);
                        try
                        {
                            AdicionarVerga(faixaVerga, parede, TipoDeVerga.Verga, vetorDirecaoExternaParede, centroVao, CintasNoVao(centroVao), instrucoesVergas, todosBlocosQueIntersectamCintas, resultado, lintel);
                        }
                        catch (Exception ex)
                        {
                            erros.Add($"{(ehPorta ? "Porta" : "Janela")} {abertura.Id} ({(lintel ? "lintel" : "verga")}): {ex.Message}");
                        }
                        finally
                        {
                            faixaVerga.Dispose();
                        }
                    }

                    if (ehPorta || !caso.Contravergas)
                        continue;

                    // Contraverga — Peitoril - 19 cm (lintel ou não: o lintel é só em cima da abertura).
                    var janela = new Janela(abertura);
                    janela.AtualizarDimensoes(14);
                    Solid faixaContraverga = CriarFaixaDaAbertura(janela.JanelaTransform, janela.Peitoril - contravergaAbaixoDoPeitoril, janela.Comprimento, extensaoContraverga, espessura);

                    try
                    {
                        XYZ centroVaoCV = new XYZ(
                            janela.JanelaTransform.Origin.X,
                            janela.JanelaTransform.Origin.Y,
                            janela.JanelaTransform.Origin.Z + janela.Peitoril - contravergaAbaixoDoPeitoril);

                        AdicionarVerga(faixaContraverga, parede, TipoDeVerga.Contraverga, vetorDirecaoExternaParede, centroVaoCV, CintasNoVao(centroVaoCV), instrucoesVergas, todosBlocosQueIntersectamCintas, resultado, lintel: false);
                    }
                    catch (Exception ex)
                    {
                        erros.Add($"Janela {abertura.Id} (contraverga): {ex.Message}");
                    }
                    finally
                    {
                        faixaContraverga.Dispose();
                    }
                }
            }

            // ============================================================
            // FASE 2 — ESCRITA (dentro da transação)
            // Cria as instâncias parede por parede e, ao final de cada parede,
            // ajusta DETALHAMENTO/H_DETALHE de todo o aço horizontal dela.
            // ============================================================
            TransactionStatus transactionStatus;
            using (Transaction tx = new Transaction(_doc, $"Armador de Paredes · {caso.Nome}"))
            {
                tx.Start();
                // Acumula avisos menores(ex.: elementos sobrepostos) para exibir todos juntos ao final,
                // em vez de interromper a criação em lote com um popup por elemento.
                tx.SetFailureHandlingOptions(
                    tx.GetFailureHandlingOptions()
                     .SetDelayedMiniWarnings(true));

                foreach (var simbolo in new[] { grauteHorizontalSymbol, simboloDoLintel }.OfType<FamilySymbol>().Where(s => !s.IsActive))
                    simbolo.Activate();
                _doc.Regenerate();

                FamilySymbol SimboloDe(bool lintel) => lintel ? simboloDoLintel! : grauteHorizontalSymbol;

                double deslocamentoDetalhamento = Cm(_regras.EspacamentoDoDetalhamentoCm);

                foreach (var parede in paredes)
                {
                    var acosDestaParede = new List<BarraCriada>();

                    foreach (var instrucao in instrucoes.Where(i => i.Parede.Id == parede.Id))
                    {
                        var barras = CriarBarras(new TrechoDeAco(SimboloDe(instrucao.Lintel), instrucao.VetorDirecaoExterna,
                            instrucao.Posicao, instrucao.Comprimento, instrucao.ParedesIntersectantes, instrucao.Rebaixo, instrucao.Lintel),
                            resultado, NomesDasParedes.De(_doc, parede.Id));

                        acosDestaParede.AddRange(barras);
                        if (instrucao.Lintel)
                            resultado.Linteis += barras.Count;
                        else
                            resultado.Cintas += barras.Count;
                    }

                    foreach (var instrucaoVerga in instrucoesVergas.Where(i => i.Parede.Id == parede.Id))
                    {
                        // Sem dobras: a extensão de apoio cumpre esse papel.
                        var barras = CriarBarras(new TrechoDeAco(SimboloDe(instrucaoVerga.Lintel), instrucaoVerga.VetorDirecaoExterna,
                            instrucaoVerga.Posicao, instrucaoVerga.Comprimento, ParedesDasDobras: null, instrucaoVerga.Rebaixo, instrucaoVerga.Lintel),
                            resultado, $"Verga/Contraverga ({NomesDasParedes.De(_doc, parede.Id)})");

                        acosDestaParede.AddRange(barras);
                        if (instrucaoVerga.Lintel)
                            resultado.Linteis += barras.Count;
                        else if (instrucaoVerga.Tipo == TipoDeVerga.Verga)
                            resultado.Vergas += barras.Count;
                        else
                            resultado.Contravergas += barras.Count;
                    }

                    // Recalcula os parâmetros por fórmula (BARRA_COMPR_RETO_TRUNCADO) antes de comparar as barras: sem
                    // isso, a última barra criada na parede ainda tem o comprimento antigo, não é reconhecida como
                    // repetida das outras e sai detalhada também (o bug do detalhamento repetido).
                    if (acosDestaParede.Count > 0)
                        _doc.Regenerate();
                    DetalhadorDeBarras.Detalhar(acosDestaParede, cotaDoDetalhamentoPorParede[parede.Id], deslocamentoDetalhamento, Cm(_regras.DesencontroDoDetalhamentoCm), _toleranciaZ);

                    // Marca de dono (agrupador): o editor de grupos replica e limpa o aço pela parede dona.
                    DonoDoAco.Marcar(acosDestaParede.Select(barra => barra.Aco), parede.WallElement);
                }

                if (caso.MarcarCanaleta)
                {
                    var jaVistos = new HashSet<ElementId>();
                    foreach (var blocoFamilyInstance in todosBlocosQueIntersectamCintas)
                    {
                        if (!jaVistos.Add(blocoFamilyInstance.Id))
                            continue;

                        if (blocoFamilyInstance.GroupId != ElementId.InvalidElementId)
                        {
                            resultado.BlocosEmGrupo++; // bloco pertence a um Group - deixa a cargo do usuário marcar canaleta manualmente
                            continue;
                        }

                        Parameter? spCanaleta = blocoFamilyInstance.LookupParameter(ParametrosDoAco.Canaleta);
                        if (spCanaleta == null)
                        {
                            erros.Add($"Bloco {blocoFamilyInstance.Id}: sem o parâmetro SP_CANALETA.");
                            continue;
                        }

                        if (spCanaleta.AsInteger() == 1)
                            continue;

                        spCanaleta.Set(1);
                        resultado.BlocosMarcados++;
                    }
                }

                // G16: parede que passou pelo armador fica com a etapa armar feita.
                JFSForge.Revit.Services.Fluxo.RepositorioDoFluxo.Concluir(_doc, paredes.Select(p => p.WallElement), JFSForge.Core.Fluxo.EtapaDaParede.Armar);
                transactionStatus = tx.Commit();
            }

            if (transactionStatus != TransactionStatus.Committed)
            {
                erros.Add($"A transação não foi concluída com sucesso (status: {transactionStatus}).");
                resultado.Cintas = resultado.Vergas = resultado.Contravergas = resultado.Linteis = 0;
                resultado.BlocosMarcados = 0;
            }
            else
            {
                // Armadas de novo: o alerta "aço limpo" delas sai da colmeia.
                JFSForge.Revit.Services.PrimeiraFiada.AcoPelasFiadas.Armadas(_doc, paredes.Select(p => p.WallElement));
            }

            return resultado;
        }

        /// <summary>
        /// Lê os blocos da faixa de uma verga/contraverga e, se houver blocos fora da cota de uma cinta, guarda a instrução.
        /// </summary>
        private void AdicionarVerga(Solid faixa, Parede parede, TipoDeVerga tipo, XYZ vetorDirecaoExterna, XYZ centroVao,
            HashSet<double> chavesDasCintas, List<InstrucaoVerga> instrucoesVergas, List<FamilyInstance> blocosMarcaveis, ResultadoDoCaso resultado, bool lintel)
        {
            var (blocos, comprimentoArmadura) = ObterBlocosEComprimentoDaFaixa(_doc, faixa, parede.VetorDirecaoParede);

            if (blocos.Count == 0)
                return;

            if (AlgumBlocoNaCotaDeCinta(blocos, chavesDasCintas))
            {
                resultado.AberturasNaCotaDaCinta++;
                return;
            }

            XYZ centro = ObterCentroDosBlocos(blocos, parede.VetorDirecaoParede, centroVao);
            double rebaixo = ObterMenorRebaixo(blocos[0]);

            instrucoesVergas.Add(new InstrucaoVerga(parede, tipo, vetorDirecaoExterna, centro, comprimentoArmadura, rebaixo, lintel));
            blocosMarcaveis.AddRange(blocos);
        }

        /// <summary>Portas e janelas da parede, nessa ordem.</summary>
        private static IEnumerable<(FamilyInstance abertura, bool ehPorta)> Aberturas(Parede parede) =>
            parede.Portas.Select(porta => (porta, true)).Concat(parede.Janelas.Select(janela => (janela, false)));

        /// <summary>Porta/janela cujo tipo tem Modelo = o modelo do lintel (Configurações › Identificação).</summary>
        private bool EhLintel(FamilyInstance abertura)
        {
            if (string.IsNullOrWhiteSpace(_regras.ModeloDoLintel))
                return false;

            var modelo = abertura.Symbol?.get_Parameter(BuiltInParameter.ALL_MODEL_MODEL)?.AsString();
            return string.Equals(modelo?.Trim(), _regras.ModeloDoLintel.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Faixa fina na altura do topo do vão (com o apoio de cada lado) e o centro do vão nessa altura.</summary>
        private (Solid faixa, XYZ centroVao) FaixaDaVerga(FamilyInstance abertura, bool ehPorta, double espessura)
        {
            Transform transformacao;
            double topoDoVao;
            double comprimento;
            if (ehPorta)
            {
                var porta = new Porta(abertura);
                porta.AtualizarDimensoes(14);
                (transformacao, topoDoVao, comprimento) = (porta.PortaTransform, porta.Altura, porta.Comprimento);
            }
            else
            {
                var janela = new Janela(abertura);
                janela.AtualizarDimensoes(14);
                (transformacao, topoDoVao, comprimento) = (janela.JanelaTransform, janela.Peitoril + janela.Altura, janela.Comprimento);
            }

            var faixa = CriarFaixaDaAbertura(transformacao, topoDoVao, comprimento, ObterExtensaoVerga(comprimento), espessura);
            var origem = transformacao.Origin;
            return (faixa, new XYZ(origem.X, origem.Y, origem.Z + topoDoVao));
        }

        /// <summary>Cota (quantizada) dos blocos logo acima do vão: a fiada onde o lintel vira cinta. Null se não há blocos.</summary>
        private double? CotaDoLintel(FamilyInstance abertura, bool ehPorta, Parede parede, double espessura)
        {
            var (faixa, _) = FaixaDaVerga(abertura, ehPorta, espessura);
            using (faixa)
            {
                var cotas = ObterBlocosQueIntersectam(_doc, faixa, parede.VetorDirecaoParede)
                    .Select(bloco => bloco.Location as LocationPoint)
                    .Where(ponto => ponto != null)
                    .Select(ponto => ponto!.Point.Z)
                    .ToList();
                return cotas.Count == 0 ? null : Quantizar(cotas.Min());
            }
        }

        /// <summary>
        /// Calcula o rebaixo (REBAIXOA/REBAIXOB) do aço horizontal a partir do bloco.
        /// Regra normal: menor valor entre SP_H_CANALETA, SP_H_CANALETA2, SP_H_BLOCO e (H_Solid - 1).
        /// Regra de prioridade: se H_Solid for diferente de 20 cm, o resultado é H_Solid - 1,
        /// sem comparar com os outros três. Sem o parâmetro H_Solid (ou sem valor), mantém a
        /// regra antiga (menor entre os três parâmetros SP_*).
        /// </summary>
        /// <summary>Barras de um trecho; um erro vira aviso do caso (com o contexto) e não para os outros trechos.</summary>
        private List<BarraCriada> CriarBarras(TrechoDeAco trecho, ResultadoDoCaso resultado, string contexto)
        {
            try
            {
                return _fabrica.Criar(trecho, resultado);
            }
            catch (Exception ex)
            {
                resultado.Erros.Add($"{contexto}: {ex.Message}");
                return new List<BarraCriada>();
            }
        }

        private double ObterMenorRebaixo(FamilyInstance bloco)
        {
            double h1 = bloco.LookupParameter("SP_H_CANALETA")?.AsDouble() ?? double.MaxValue;
            double h2 = bloco.LookupParameter("SP_H_CANALETA2")?.AsDouble() ?? double.MaxValue;
            double h3 = bloco.LookupParameter("SP_H_BLOCO")?.AsDouble() ?? double.MaxValue;

            // Procura H_Solid na instância e, se não achar, no tipo.
            Parameter? hSolid = bloco.LookupParameter(ParametroHSolid)
                ?? bloco.Symbol.LookupParameter(ParametroHSolid);

            // Sem o parâmetro (ou sem valor), mantém o comportamento anterior.
            if (hSolid == null || !hSolid.HasValue)
                return Math.Min(h1, Math.Min(h2, h3));

            double hSolidCm = EmCm(hSolid.AsDouble());
            double hSolidMenosUm = Cm(hSolidCm - SubtracaoHSolidCm);

            // H_Solid diferente do padrão: o valor derivado dele tem prioridade.
            if (Math.Abs(hSolidCm - AlturaPadraoHSolidCm) > ToleranciaHSolidCm)
                return hSolidMenosUm;

            return Math.Min(Math.Min(h1, h2), Math.Min(h3, hSolidMenosUm));
        }

        /// <summary>
        /// Faixas externas da parede em pés ao longo da linha de localização (de p0 a p1); null = parede inteira. A faixa
        /// que começa ou termina numa ponta da parede vai até a ponta da linha (o nó da ponta pode cair fora dela).
        /// </summary>
        private static List<(double inicio, double fim)>? FaixasAoLongoDaParede(
            IReadOnlyDictionary<ElementId, IReadOnlyList<FaixaExterna>>? faixasParciais, ElementId parede, XYZ p0, XYZ p1)
        {
            if (faixasParciais == null || !faixasParciais.TryGetValue(parede, out var faixas))
                return null;

            double comprimento = p0.DistanceTo(p1);
            return faixas
                .Select(faixa => (
                    inicio: faixa.NaPontaInicial ? 0 : Math.Max(0, Cm(faixa.InicioCm)),
                    fim: faixa.NaPontaFinal ? comprimento : Math.Min(comprimento, Cm(faixa.FimCm))))
                .Where(faixa => faixa.fim > faixa.inicio)
                .ToList();
        }

        /// <summary>Paredes dos nós de divisa (trecho externo / interno) da parede, pelo grafo do perímetro.</summary>
        private IEnumerable<Wall> ParedesNasDivisas(IReadOnlyDictionary<ElementId, IReadOnlyList<FaixaExterna>> faixasParciais, ElementId parede) =>
            faixasParciais[parede]
                .SelectMany(faixa => faixa.ParedesNasDivisas)
                .Select(id => long.TryParse(id, out var valor) ? _doc.GetElement(new ElementId(valor)) : null)
                .OfType<Wall>();

        private static Solid CriarSolidoFaixa(XYZ p0, XYZ p1, double espessura)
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
        /// Cria uma faixa fina horizontal a uma altura Z relativa à origem da abertura (porta/janela).
        /// </summary>
        private static Solid CriarFaixaDaAbertura(Transform aberturaTransform, double alturaZRelativa, double comprimento, double extensao, double espessuraFaixa)
        {
            XYZ origem = aberturaTransform.Origin;
            XYZ direcaoAoLongoDoVao = aberturaTransform.BasisX; // assumindo alinhado com a direção da parede

            XYZ centro = new XYZ(origem.X, origem.Y, origem.Z + alturaZRelativa);

            double meiaFaixa = comprimento / 2 + extensao;
            XYZ p0 = centro - direcaoAoLongoDoVao * meiaFaixa;
            XYZ p1 = centro + direcaoAoLongoDoVao * meiaFaixa;

            return CriarSolidoFaixa(p0, p1, espessuraFaixa);
        }

        /// <summary>Regra construtiva: vão até o limite usa o apoio curto de cada lado; acima disso, o longo.</summary>
        private double ObterExtensaoVerga(double comprimentoVao)
        {
            double extensaoCm = EmCm(comprimentoVao) <= _regras.VaoLimiteCm ? _regras.ApoioVaoCurtoCm : _regras.ApoioVaoLongoCm;
            return Cm(extensaoCm);
        }

        /// <summary>
        /// Todos os blocos tocados pela faixa e a soma dos comprimentos deles — a armadura nunca é cortada no meio de um bloco.
        /// </summary>
        private (List<FamilyInstance> blocos, double comprimentoArmadura) ObterBlocosEComprimentoDaFaixa(
            Document doc, Solid faixa, XYZ direcaoParede)
        {
            List<FamilyInstance> blocos = ObterBlocosQueIntersectam(doc, faixa, direcaoParede);

            double comprimentoArmadura = blocos
                .Select(fi => new Bloco(fi))
                .Sum(b => Cm(b.BlocoComprimento));

            return (blocos, comprimentoArmadura);
        }

        /// <summary>
        /// Ponto médio entre a borda mais à esquerda e a mais à direita dos blocos, ao longo da parede.
        /// A cota Z e o deslocamento perpendicular vêm do ponto de referência (posição da abertura).
        /// </summary>
        private static XYZ ObterCentroDosBlocos(List<FamilyInstance> blocos, XYZ direcaoAoLongoDoVao, XYZ pontoReferencia)
        {
            double minProjecao = double.MaxValue;
            double maxProjecao = double.MinValue;

            foreach (var fi in blocos)
            {
                Bloco bloco = new Bloco(fi);
                XYZ posicaoBloco = bloco.BlocoTransform.Origin;
                double meioComprimento = Cm(bloco.BlocoComprimento) / 2;

                double projecao = (posicaoBloco - pontoReferencia).DotProduct(direcaoAoLongoDoVao);

                minProjecao = Math.Min(minProjecao, projecao - meioComprimento);
                maxProjecao = Math.Max(maxProjecao, projecao + meioComprimento);
            }

            double centroProjecao = (minProjecao + maxProjecao) / 2;

            return pontoReferencia + direcaoAoLongoDoVao * centroProjecao;
        }

        private static (Solid solido, GeometryElement? geometriaOrigem) ObterSolidoDeAberturas(Element element)
        {
            var geomOptions = new Options
            {
                ComputeReferences = false,
                DetailLevel = ViewDetailLevel.Fine,
                IncludeNonVisibleObjects = true
            };

            GeometryElement geomElement = element.get_Geometry(geomOptions);

            if (geomElement == null) return (null!, null);

            foreach (GeometryObject geomObj in geomElement)
            {
                if (geomObj is Solid solid && solid.Volume > 0)
                    return (solid, geomElement);

                if (geomObj is GeometryInstance geomInstance)
                {
                    foreach (GeometryObject instanceObj in geomInstance.GetInstanceGeometry())
                    {
                        if (instanceObj is Solid instanceSolid && instanceSolid.Volume > 0)
                            return (instanceSolid, geomElement);
                    }
                }
            }

            // Nenhum Solid válido encontrado — nada a devolver, descarta aqui mesmo.
            geomElement.Dispose();
            return (null!, null);
        }

        private static Solid? UnirSolidos(IEnumerable<Solid> solidos)
        {
            Solid? resultado = null;
            bool resultadoEhIntermediario = false; // true quando 'resultado' veio de ExecuteBooleanOperation (seguro disposar)

            foreach (var solido in solidos)
            {
                if (resultado == null)
                {
                    resultado = solido;
                    resultadoEhIntermediario = false; // este veio "cru" de ObterSolidoDeAberturas, não disposar
                    continue;
                }

                try
                {
                    Solid novoResultado = BooleanOperationsUtils.ExecuteBooleanOperation(
                        resultado,
                        solido,
                        BooleanOperationsType.Union);

                    if (resultadoEhIntermediario)
                        resultado.Dispose();

                    resultado = novoResultado;
                    resultadoEhIntermediario = true;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Falha ao unir sólidos: {ex.Message}");
                }
            }

            return resultado;
        }

        private List<(XYZ centro, double comprimento)> ObterCentrosEComprimentos(Solid solidoPerfil, Solid? solidoAberturas)
        {
            var resultado = new List<(XYZ centro, double comprimento)>();
            double comprimentoMinimo = Cm(_regras.ComprimentoMinimoCm);

            // Assume que a menor face do sólido extrudado é a seção transversal (ponta do perfil).
            double areaPerfil = solidoPerfil.Faces
                .Cast<Face>()
                .Min(f => f.Area);

            // Sem aberturas: a cinta não precisa ser cortada, usa o perfil inteiro
            if (solidoAberturas == null)
            {
                double comprimentoPerfil = solidoPerfil.Volume / areaPerfil;

                if (comprimentoPerfil >= comprimentoMinimo)
                    resultado.Add((solidoPerfil.ComputeCentroid(), comprimentoPerfil));

                return resultado;
            }

            Solid diferenca;
            try
            {
                diferenca = BooleanOperationsUtils.ExecuteBooleanOperation(
                    solidoPerfil,
                    solidoAberturas,
                    BooleanOperationsType.Difference);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    $"Falha ao calcular diferença de sólidos para a cinta: {ex.Message}", ex);
            }

            using (diferenca)
            {
                if (diferenca == null || diferenca.Volume <= 0)
                    return resultado;

                IList<Solid> solidos = SolidUtils.SplitVolumes(diferenca);

                foreach (Solid solido in solidos)
                {
                    double comprimento = solido.Volume / areaPerfil;

                    if (comprimento >= comprimentoMinimo)
                        resultado.Add((solido.ComputeCentroid(), comprimento));

                    solido.Dispose();
                }
            }

            return resultado;
        }

        private static List<FamilyInstance> ObterBlocosQueIntersectam(Document doc, Solid solidoFino, XYZ direcaoParede)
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
                        new FilterStringEquals(), "Bloco")))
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

        private static ICollection<Wall> GetWallsConnectedToWall(Document document, Wall targetWall)
        {
            if (targetWall.Location is not LocationCurve targetLocation) return new List<Wall>();

            Curve targetCurve = targetLocation.Curve;

            // Expande o BoundingBox da target wall pela tolerância, para garantir que paredes em T sejam capturadas.
            BoundingBoxXYZ bb = targetWall.get_BoundingBox(null);
            double tolerance = 0.01;

            Outline outline = new Outline(
                new XYZ(bb.Min.X - tolerance, bb.Min.Y - tolerance, bb.Min.Z - tolerance),
                new XYZ(bb.Max.X + tolerance, bb.Max.Y + tolerance, bb.Max.Z + tolerance));

            IList<Wall> candidatos = new FilteredElementCollector(document)
                .OfCategory(BuiltInCategory.OST_Walls)
                .WhereElementIsNotElementType()
                .WherePasses(new ExclusionFilter(new List<ElementId> { targetWall.Id }))
                .WherePasses(new BoundingBoxIntersectsFilter(outline))
                .Cast<Wall>()
                .ToList();

            XYZ alvoStart = targetCurve.GetEndPoint(0);
            XYZ alvoEnd = targetCurve.GetEndPoint(1);

            return candidatos
                .Where(w =>
                {
                    if (w.Location is not LocationCurve loc) return false;

                    Curve candidataCurve = loc.Curve;

                    IntersectionResult projCandidataStart = targetCurve.Project(candidataCurve.GetEndPoint(0));
                    IntersectionResult projCandidataEnd = targetCurve.Project(candidataCurve.GetEndPoint(1));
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

        private bool AlgumBlocoNaCotaDeCinta(List<FamilyInstance> blocos, HashSet<double> cotasCintaZ)
        {
            foreach (var fi in blocos)
            {
                if (fi.Location is not LocationPoint locationPoint)
                    continue;

                if (cotasCintaZ.Contains(Quantizar(locationPoint.Point.Z)))
                    return true;
            }

            return false;
        }
    }
}
