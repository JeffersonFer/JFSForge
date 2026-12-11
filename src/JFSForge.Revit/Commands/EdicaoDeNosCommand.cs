using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Nos;
using JFSForge.Revit.Application;
using JFSForge.Core.Fluxo;
using JFSForge.Revit.Services.Agrupador;
using JFSForge.Revit.Services.Fluxo;
using JFSForge.Revit.Services.PrimeiraFiada;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// Edição de nós (D23): clica duas paredes e a amarração dos nós entre elas é invertida — no L passa a outra parede, no
    /// T/cruz o 54 troca de parede. Se as duas não se encontram, inverte os nós de cada uma com a parede que liga as duas.
    /// As paredes de cada nó são refeitas (1ª fiada e, se havia, a 2ª), nó por nó: a vista aproxima o nó, as paredes
    /// ficam azuis, a troca acontece e elas ficam verdes, com uma pausa (Configurações › Fiada) para ver.
    /// Tudo num grupo de transações: um Ctrl+Z desfaz.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    internal class EdicaoDeNosCommand : IExternalCommand
    {
        private const string Titulo = "Edição de nós";

        /// <summary>Meia largura da área mostrada em volta do nó.</summary>
        private const double RaioDoZoomCm = 180;

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
            => Executar(commandData, Titulo, EscolherDuasParedes);

        /// <summary>Clica duas paredes (a primeira fica azul); null = cancelado.</summary>
        private static List<Wall>? EscolherDuasParedes(UIDocument documentoDaInterface, CoresDaEdicao cores, string titulo)
        {
            var primeira = ParedesEmSequencia.Clicar(documentoDaInterface, $"{titulo}: clique a primeira parede");
            if (primeira == null)
                return null;
            ParedesEmSequencia.Pintar(documentoDaInterface, "Marcar parede", () => cores.MarcarComoPendente(primeira));

            var segunda = ParedesEmSequencia.Clicar(documentoDaInterface, $"{titulo}: clique a segunda parede");
            return segunda == null || segunda.Id == primeira.Id ? null : new List<Wall> { primeira, segunda };
        }

        /// <summary>
        /// Fluxo comum às variações (D23): escolhe as paredes, acha os nós (<see cref="NosParaInverter.EscolherEmSequencia"/>;
        /// com duas paredes é o mesmo que <see cref="NosParaInverter.Escolher"/>) e inverte um nó atrás do outro.
        /// </summary>
        internal static Result Executar(ExternalCommandData commandData, string titulo,
                                        Func<UIDocument, CoresDaEdicao, string, List<Wall>?> escolherParedes)
        {
            if (!ControleExpiracao.EstaValido())
            {
                TaskDialog.Show("JFS Forge - Versão Expirada", ControleExpiracao.ObterMensagemExpiracao());
                return Result.Failed;
            }

            var documentoDaInterface = commandData.Application.ActiveUIDocument;
            var documento = documentoDaInterface.Document;
            var configuracaoCarregada = RepositorioDeConfiguracao.Carregar(documento);
            var configuracao = configuracaoCarregada.Configuracao;
            var pausa = TimeSpan.FromSeconds(configuracao.Edicao.PausaNaEdicaoDeNosSegundos);

            documentoDaInterface.Selection.SetElementIds(new List<ElementId>());
            var vista = documentoDaInterface.GetOpenUIViews().FirstOrDefault(aberta => aberta.ViewId == documento.ActiveView.Id);
            var zoomDeAntes = vista?.GetZoomCorners();

            using var grupo = new TransactionGroup(documento, "Edição de nós");
            grupo.Start();
            var cores = new CoresDaEdicao(documento, documento.ActiveView);
            var resultados = new List<ResultadoDaEdicaoDoNo>();

            try
            {
                var escolhidas = escolherParedes(documentoDaInterface, cores, titulo);
                if (escolhidas != null && escolhidas.Count >= 2)
                    escolhidas = PortaoDoAgrupador.ResolverParaFiadas(documentoDaInterface, escolhidas, titulo, umaPorGrupo: false);
                if (escolhidas == null || escolhidas.Count < 2)
                    return Cancelar(grupo);

                var nos = EscolherNos(documento, escolhidas, configuracao, titulo);
                if (nos == null)
                    return Cancelar(grupo);
                if (nos.Count == 0)
                {
                    TaskDialog.Show(titulo, "As paredes escolhidas não se encontram, nem encontram uma mesma terceira parede: não há nó para inverter.");
                    return Cancelar(grupo);
                }

                ParedesEmSequencia.MarcarComoPendentes(documentoDaInterface, cores,
                    EdicaoDeNo.ParedesDoModelo(documento, nos.SelectMany(no => no.Paredes).Distinct()));

                foreach (var no in nos)
                {
                    Aproximar(documentoDaInterface, vista, no);
                    Esperar(pausa);

                    var resultado = EdicaoDeNo.Processar(documento, no, configuracao);
                    resultados.Add(resultado);
                    if (resultado.Erro == null)
                        ParedesEmSequencia.Pintar(documentoDaInterface, "Nó pronto", () =>
                        {
                            foreach (var parede in resultado.Paredes)
                                cores.MarcarComoProcessada(parede);
                        });
                    Esperar(pausa);
                }

                RestaurarCores(documento, cores, resultados);
                RegistrarEtapa(documento, resultados.Where(r => r.Erro == null).SelectMany(r => r.Paredes).DistinctBy(p => p.Id).ToList());
                grupo.Assimilate();
            }
            catch (Exception erro)
            {
                if (grupo.HasStarted())
                    grupo.RollBack();
                TaskDialog.Show(titulo, $"A edição de nós foi desfeita por um erro inesperado:\n{erro.Message}");
                return Result.Failed;
            }
            finally
            {
                if (vista != null && zoomDeAntes is { Count: 2 })
                    vista.ZoomAndCenterRectangle(zoomDeAntes[0], zoomDeAntes[1]);
            }

            MostrarResumo(titulo, resultados, configuracaoCarregada.Avisos);

            var paredesEditadas = resultados.SelectMany(resultado => resultado.Paredes).DistinctBy(parede => parede.Id).ToList();
            var paredesParaRevisar = ParedesDoComando.TentarLer(documento, paredesEditadas, configuracao, out _);
            if (paredesParaRevisar != null)
                RevisorDeSubstituicoes.Revisar(documentoDaInterface, paredesParaRevisar, configuracao, configuracao.AlturaDaFiadaCm);
            FiadasMudaram.PrimeiraESegunda(commandData.Application, documento, paredesEditadas);

            return Result.Succeeded;
        }

        /// <summary>G16: nó refeito conta como etapa fiadas nas paredes do nó (reabre completar, compatibilizar e armar).</summary>
        private static void RegistrarEtapa(Document documento, List<Wall> paredes)
        {
            if (paredes.Count == 0)
                return;
            using var transacao = new Transaction(documento, "Fluxo da parede · nós");
            transacao.Start();
            RepositorioDoFluxo.Concluir(documento, paredes, EtapaDaParede.Fiadas);
            transacao.Commit();
        }

        private static Result Cancelar(TransactionGroup grupo)
        {
            grupo.RollBack();
            return Result.Cancelled;
        }

        /// <summary>Nós a inverter (D23); null se as paredes não puderam ser lidas (já avisado).</summary>
        private static List<NoAlvo>? EscolherNos(Document documento, List<Wall> escolhidas, ConfiguracaoPrimeiraFiada configuracao, string titulo)
        {
            var paredes = ParedesDoComando.Ler(documento, escolhidas, configuracao, titulo);
            if (paredes == null)
                return null;

            var grafo = MontadorDeGrafo.Montar(paredes.EixosPorId.Values, configuracao.Tolerancias);
            return NosParaInverter.EscolherEmSequencia(grafo, escolhidas.Select(LeitorDeParedes.IdDoEixo).ToList())
                .Select(NoAlvo.De)
                .ToList();
        }

        private static void Aproximar(UIDocument documentoDaInterface, UIView? vista, NoAlvo no)
        {
            if (vista == null)
                return;

            var raio = LeitorDeParedes.EmUnidadesInternas(RaioDoZoomCm);
            var x = LeitorDeParedes.EmUnidadesInternas(no.Posicao.X);
            var y = LeitorDeParedes.EmUnidadesInternas(no.Posicao.Y);
            vista.ZoomAndCenterRectangle(new XYZ(x - raio, y - raio, 0), new XYZ(x + raio, y + raio, 0));
            documentoDaInterface.RefreshActiveView();
        }

        private static void Esperar(TimeSpan pausa)
        {
            if (pausa > TimeSpan.Zero)
                Thread.Sleep(pausa);
        }

        /// <summary>Cores de antes de volta; vale o último resultado de cada parede (uma parede pode estar em dois nós).</summary>
        private static void RestaurarCores(Document documento, CoresDaEdicao cores, List<ResultadoDaEdicaoDoNo> resultados)
        {
            var foraDoModuloNoUltimo = new Dictionary<ElementId, bool>();
            foreach (var resultado in resultados.Where(resultado => resultado.Erro == null))
            foreach (var parede in resultado.Paredes)
                foraDoModuloNoUltimo[parede.Id] = resultado.ParedesForaDoModulo.Contains(LeitorDeParedes.IdDoEixo(parede));

            var foraDoModulo = foraDoModuloNoUltimo.Where(item => item.Value).Select(item => item.Key).ToHashSet();
            ParedesEmSequencia.RestaurarCores(documento, cores, foraDoModulo, foraDoModuloNoUltimo.ContainsKey);
        }

        private static void MostrarResumo(string titulo, List<ResultadoDaEdicaoDoNo> resultados, IEnumerable<string> avisosDaConfiguracao)
        {
            var feitos = resultados.Count(resultado => resultado.Erro == null);
            var comErro = resultados.Count - feitos;

            var texto = $"Nós invertidos: {feitos} de {resultados.Count}" +
                        $"\nBlocos na 1ª fiada: {resultados.Sum(resultado => resultado.BlocosNaPrimeira)}";
            if (resultados.Any(resultado => resultado.SegundaRefeita))
                texto += $"\nBlocos na 2ª fiada (refeita sobre a 1ª nova): {resultados.Sum(resultado => resultado.BlocosNaSegunda)}";
            if (resultados.Any(resultado => resultado.ParedesForaDoModulo.Count > 0))
                texto += "\n\nParedes com juntas variáveis ficaram vermelhas.";
            if (comErro > 0)
                texto += $"\n{comErro} nó(s) com problema — ver detalhes.";
            texto += "\n\nPara desfazer tudo: Ctrl+Z (uma vez).";

            var linhas = resultados.Select((resultado, indice) => $"{indice + 1}. {Descricao(resultado)}");
            var detalhes = string.Join("\n", linhas);
            var avisos = avisosDaConfiguracao.ToList();
            if (avisos.Count > 0)
                detalhes += "\n\nCONFIGURAÇÃO\n" + string.Join("\n", avisos);

            new TaskDialog(titulo)
            {
                MainInstruction = comErro == 0 ? "Amarração invertida" : "Edição de nós com problemas",
                MainContent = texto,
                ExpandedContent = detalhes,
            }.Show();
        }

        private static string Descricao(ResultadoDaEdicaoDoNo resultado)
        {
            var no = resultado.No;
            var texto = $"{no.Tipo} entre {string.Join(", ", no.Paredes)}";
            if (resultado.Erro != null)
                return texto + ": ⚠ " + resultado.Erro;

            texto += $": passava {Paredes(resultado.PassavaAntes)} → passa {Paredes(resultado.PassaAgora)}";
            texto += $"; 1ª {resultado.BlocosNaPrimeira} blocos";
            if (resultado.SegundaRefeita)
                texto += $", 2ª {resultado.BlocosNaSegunda} blocos";
            if (resultado.Avisos.Count > 0)
                texto += "; " + string.Join("; ", resultado.Avisos);
            return texto;
        }

        private static string Paredes(IReadOnlySet<string> paredes) => paredes.Count == 0 ? "(sem blocos)" : string.Join(" e ", paredes);
    }
}
