using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Nos;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>
    /// Como as variações sequenciais da 1ª fiada definem a ordem das paredes (D21). Compartilhado pelos botões "só 1ª" e
    /// "1ª + 2ª", para a mesma seleção/clique valer nos dois.
    /// </summary>
    internal static class OrdensDaPrimeiraFiada
    {
        /// <summary>Pela parede inicial: clica a inicial e a ordem espalha pelos encontros.</summary>
        public static PrimeiraFiadaEmSequencia.DefinirOrdem PelaParedeInicial(string titulo)
            => (documentoDaInterface, cores, configuracao) => DefinirPelaParedeInicial(documentoDaInterface, cores, configuracao, titulo);

        /// <summary>Pela ordem dos cliques do usuário.</summary>
        public static PrimeiraFiadaEmSequencia.DefinirOrdem PelaOrdem(string titulo)
            => (documentoDaInterface, cores, _) => ParedesEmSequencia.EscolherEmOrdem(documentoDaInterface, cores, titulo);

        private static List<Wall>? DefinirPelaParedeInicial(UIDocument documentoDaInterface, CoresDaEdicao cores, ConfiguracaoPrimeiraFiada configuracao, string titulo)
        {
            var selecionadas = SelecaoDeParedesEstruturais.Obter(documentoDaInterface, titulo, "Selecione as paredes estruturais para a 1ª fiada");
            if (selecionadas == null)
                return null;

            // Sem seleção ativa: o destaque esconderia as cores.
            documentoDaInterface.Selection.SetElementIds(new List<ElementId>());

            var inicial = selecionadas.Count == 1
                ? selecionadas[0]
                : ParedesEmSequencia.Clicar(documentoDaInterface, $"{titulo}: clique a parede por onde a modulação começa",
                    selecionadas.Select(parede => parede.Id).ToHashSet());
            if (inicial == null)
                return null;

            var paredes = ParedesDoComando.Ler(documentoDaInterface.Document, selecionadas, configuracao, titulo);
            if (paredes == null)
                return null;

            var paredeInicial = paredes.Processadas.FirstOrDefault(parede => parede.Parede.Id == inicial.Id);
            if (paredeInicial == null)
            {
                TaskDialog.Show(titulo, "A parede inicial não pôde ser lida.\n\n" + string.Join("\n", paredes.Avisos));
                return null;
            }

            var paredePorEixo = paredes.Processadas.ToDictionary(parede => parede.Eixo.Id, parede => parede.Parede);
            var ordem = OrdemPelaParedeInicial
                .Calcular(paredes.Processadas.Select(parede => parede.Eixo).ToList(), paredeInicial.Eixo.Id, configuracao.Tolerancias)
                .Select(eixoId => paredePorEixo[eixoId])
                .ToList();

            ParedesEmSequencia.MarcarComoPendentes(documentoDaInterface, cores, ordem);
            return ordem;
        }
    }
}
