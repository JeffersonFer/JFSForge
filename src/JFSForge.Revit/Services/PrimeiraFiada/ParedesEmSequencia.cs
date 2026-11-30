using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Revit.Domain.SelectionFilters;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>
    /// Peças comuns aos comandos que processam paredes uma a uma, numa ordem (Edição D20, 1ª Fiada pela parede inicial e
    /// pela ordem D21): cliques em ordem, pintura azul/verde e cores de volta no fim. Chamar dentro de um TransactionGroup.
    /// </summary>
    internal static class ParedesEmSequencia
    {
        /// <summary>Uma parede estrutural clicada (só entre <paramref name="permitidas"/>, se dado), ou null no Esc.</summary>
        public static Wall? Clicar(UIDocument documentoDaInterface, string pedido, IReadOnlySet<ElementId>? permitidas = null)
        {
            try
            {
                ISelectionFilter filtro = permitidas == null ? new ParedeEstruturalFilter() : new SoEstas(permitidas);
                var referencia = documentoDaInterface.Selection.PickObject(ObjectType.Element, filtro, pedido);
                return documentoDaInterface.Document.GetElement(referencia) as Wall;
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                return null;
            }
        }

        /// <summary>Cliques até o Esc; cada parede fica azul. Clicar de novo a mesma não repete.</summary>
        public static List<Wall> EscolherEmOrdem(UIDocument documentoDaInterface, CoresDaEdicao cores, string tituloDoComando)
        {
            var escolhidas = new List<Wall>();
            while (Clicar(documentoDaInterface, $"{tituloDoComando}: clique as paredes na ordem em que devem ser feitas ({escolhidas.Count} até agora) — Esc termina") is { } parede)
            {
                if (escolhidas.Any(escolhida => escolhida.Id == parede.Id))
                    continue;

                escolhidas.Add(parede);
                Pintar(documentoDaInterface, "Marcar parede", () => cores.MarcarComoPendente(parede));
            }

            return escolhidas;
        }

        /// <summary>Todas azuis de uma vez (ordem já definida).</summary>
        public static void MarcarComoPendentes(UIDocument documentoDaInterface, CoresDaEdicao cores, IEnumerable<Wall> paredes)
            => Pintar(documentoDaInterface, "Marcar paredes", () =>
            {
                foreach (var parede in paredes)
                    cores.MarcarComoPendente(parede);
            });

        /// <summary>Refaz as fiadas da parede (<see cref="EdicaoDeParede"/>) e, dando certo, pinta de verde.</summary>
        public static ResultadoDaEdicaoDaParede ProcessarEPintar(UIDocument documentoDaInterface, Wall parede, ConfiguracaoPrimeiraFiada configuracao,
                                                                 FiadasDaEdicao fiadas, CoresDaEdicao cores, bool avisarSegundaAntiga = true)
        {
            var resultado = EdicaoDeParede.Processar(documentoDaInterface.Document, parede, configuracao, fiadas, avisarSegundaAntiga);
            if (resultado.Erro == null)
                Pintar(documentoDaInterface, "Parede pronta", () => cores.MarcarComoProcessada(parede));
            return resultado;
        }

        /// <summary>
        /// Cores de antes de volta; fora do módulo = vermelho. Quando a 1ª foi refeita, a parede que agora fecha perde o nosso
        /// vermelho; com a 2ª sozinha, não (pode estar vermelha pela 1ª).
        /// </summary>
        public static void RestaurarCores(Document documento, CoresDaEdicao cores, IReadOnlyList<ResultadoDaEdicaoDaParede> resultados, bool primeiraFoiRefeita)
        {
            var foraDoModulo = resultados.Where(resultado => resultado.ForaDoModulo).Select(resultado => resultado.Parede.Id).ToHashSet();
            var refeitas = resultados.Where(resultado => resultado.Erro == null).Select(resultado => resultado.Parede.Id).ToHashSet();
            RestaurarCores(documento, cores, foraDoModulo, id => primeiraFoiRefeita && refeitas.Contains(id));
        }

        /// <summary>Cores de antes de volta numa transação curta; as de <paramref name="foraDoModulo"/> ficam vermelhas.</summary>
        public static void RestaurarCores(Document documento, CoresDaEdicao cores, IReadOnlySet<ElementId> foraDoModulo, Func<ElementId, bool> podeTirarOVermelho)
        {
            using var transacao = new Transaction(documento, "Cores de volta");
            transacao.Start();
            cores.Restaurar(foraDoModulo, podeTirarOVermelho);
            transacao.Commit();
        }

        /// <summary>Uma pintura numa transação curta, já mostrada na vista (o usuário acompanha parede por parede).</summary>
        public static void Pintar(UIDocument documentoDaInterface, string nome, Action pintura)
        {
            using (var transacao = new Transaction(documentoDaInterface.Document, nome))
            {
                transacao.Start();
                pintura();
                transacao.Commit();
            }

            documentoDaInterface.RefreshActiveView();
        }

        /// <summary>Texto de uma parede no resumo: blocos, juntas variáveis, erro e avisos.</summary>
        public static string DescricaoDaParede(ResultadoDaEdicaoDaParede resultado, FiadasDaEdicao fiadas)
        {
            var partes = new List<string>();
            if (fiadas != FiadasDaEdicao.Segunda && (resultado.BlocosNaPrimeira > 0 || resultado.Erro == null))
                partes.Add($"1ª {resultado.BlocosNaPrimeira} blocos{DescricaoDasJuntas(resultado.JuntasVariaveisNaPrimeira)}");
            if (fiadas != FiadasDaEdicao.Primeira && resultado.Erro == null)
                partes.Add($"2ª {resultado.BlocosNaSegunda} blocos{DescricaoDasJuntas(resultado.JuntasVariaveisNaSegunda)}");
            if (resultado.Erro != null)
                partes.Add("⚠ " + resultado.Erro);
            partes.AddRange(resultado.Avisos);
            return string.Join("; ", partes);
        }

        private static string DescricaoDasJuntas(List<Core.PrimeiraFiada.Modulacao.TrechoComJuntaVariavel> trechos)
        {
            if (trechos.Count == 0)
                return "";
            var juntas = trechos.Select(trecho => trecho.JuntaRealCm).ToList();
            return $" (juntas variáveis de {juntas.Min():0.##} a {juntas.Max():0.##} cm)";
        }

        /// <summary>Só deixa clicar as paredes indicadas (a parede inicial tem de ser uma das selecionadas).</summary>
        private sealed class SoEstas : ISelectionFilter
        {
            private readonly IReadOnlySet<ElementId> permitidas;

            public SoEstas(IReadOnlySet<ElementId> permitidas) => this.permitidas = permitidas;

            public bool AllowElement(Element elemento) => permitidas.Contains(elemento.Id);

            public bool AllowReference(Reference referencia, XYZ ponto) => false;
        }
    }
}
