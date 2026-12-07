using Autodesk.Revit.DB;
using JFSForge.Core.Elevacoes;

namespace JFSForge.Revit.Services.Elevacoes
{
    /// <summary>
    /// Elevações de detalhe e conferência das novas: marcar/desmarcar "É detalhe", conferir, renomear, as regras pelo nome
    /// e o que as mantém em dia — soltar dos conjuntos as que viraram detalhe pelo nome e o filtro vermelho
    /// (<see cref="FiltroDeDetalhes"/>). Usadas pelo Gerenciador, pelas etapas de <see cref="OperacoesDeElevacoes"/> e
    /// pela <see cref="VigiaDoFiltroDeDetalhes"/>.
    /// </summary>
    internal static class OperacoesDeDetalhes
    {
        /// <summary>Os prefixos das elevações de parede (um por tipo de parede das categorias incluídas): nenhuma regra pode pegar esses nomes.</summary>
        public static IEnumerable<string> PrefixosEmUso(Document doc, DadosDasElevacoes dados) =>
            GestaoDeElevacoes.Tipos(doc, dados).Select(tipo => tipo.Prefixo).Distinct();

        /// <summary>Nomes das transações de manutenção (a vigia do filtro não reage a elas).</summary>
        public const string TransacaoDoFiltro = "Elevações · filtro de detalhes";
        public const string TransacaoDeSoltarDetalhes = "Elevações · soltar elevações de detalhe";

        /// <summary>
        /// Deixa os detalhes em dia antes e depois de qualquer ação: solta dos conjuntos as elevações que viraram detalhe
        /// pelo nome e acerta o filtro. Devolve os nomes soltos e o que não deu para fazer no filtro (ou null).
        /// </summary>
        public static (List<string> Soltas, string? ProblemaDoFiltro) ManterEmDia(Document doc)
        {
            var soltas = SoltarDetalhesPeloNome(doc);
            return (soltas, SincronizarFiltro(doc));
        }

        /// <summary>
        /// Elevação de conjunto cujo nome passou a ter um texto das regras de detalhe (foi renomeada ou a regra é nova): sai
        /// do conjunto e vira detalhe, a conferir. O conjunto fica sem elevação. Sem nenhuma, não abre transação. Devolve os nomes.
        /// </summary>
        public static List<string> SoltarDetalhesPeloNome(Document doc)
        {
            if (ServicoDeElevacoes.ConjuntosComDetalhePeloNome(doc, RepositorioDeElevacoes.Carregar(doc)).Count == 0)
                return new List<string>();
            return RepositorioDeElevacoes.NaTransacao(doc, TransacaoDeSoltarDetalhes, dados =>
            {
                var nomes = new List<string>();
                foreach (var conjunto in ServicoDeElevacoes.ConjuntosComDetalhePeloNome(doc, dados))
                {
                    nomes.Add(ServicoDeElevacoes.Vista(doc, conjunto)!.Name);
                    conjunto.Elevacao = null;
                }
                return nomes;
            });
        }

        /// <summary>Deixa o filtro vermelho em dia; só abre transação se algo muda. Devolve o que não deu para fazer, ou null.</summary>
        public static string? SincronizarFiltro(Document doc)
        {
            var dados = RepositorioDeElevacoes.Carregar(doc);
            var haDetalhesPeloNome = ServicoDeElevacoes.ElevacoesDeDetalhe(doc, dados).Any(item => item.Regra != null);
            if (!FiltroDeDetalhes.PrecisaSincronizar(doc, dados, haDetalhesPeloNome))
                return null;

            using var transacao = new Transaction(doc, TransacaoDoFiltro);
            transacao.Start();
            var problema = FiltroDeDetalhes.Sincronizar(doc, dados, haDetalhesPeloNome);
            transacao.Commit();
            return problema;
        }

        /// <summary>
        /// Marca (ou desmarca) elevações sem vínculo como de detalhe: saem da lista de sem vínculo, do Vincular e das
        /// etapas (e das folhas de elevações). Desmarcada, volta a ser uma elevação sem vínculo.
        /// </summary>
        public static ResultadoDeElevacoes MarcarComoDetalhe(Document doc, IReadOnlyCollection<long> elevacoes, bool detalhe)
        {
            var nomes = elevacoes.Select(id => doc.GetElement(new ElementId(id)) as ViewSection).OfType<ViewSection>().Select(vista => vista.Name).ToList();
            var mudaram = RepositorioDeElevacoes.NaTransacao(doc, detalhe ? "Elevações · marcar como detalhe" : "Elevações · desmarcar detalhe",
                dados => dados.MarcarComoDetalhe(elevacoes, detalhe));
            if (mudaram == 0)
                return ResultadoDeElevacoes.Aviso("Nada mudou", new[] { "A lista foi atualizada." });
            return ResultadoDeElevacoes.Sucesso(
                detalhe ? $"{mudaram} elevação(ões) marcada(s) como detalhe" : $"{mudaram} elevação(ões) de volta a sem vínculo",
                new[] { OperacoesDeElevacoes.Resumir(nomes) });
        }

        /// <summary>
        /// O usuário conferiu as elevações novas sem vínculo (marcou as de detalhe antes): as demais são de parede e as
        /// etapas destravam. Só as que ele viu (os ids da lista); uma que surgiu depois continua nova.
        /// </summary>
        public static ResultadoDeElevacoes ConferirElevacoes(Document doc, IReadOnlyCollection<long> elevacoes)
        {
            var conferidas = RepositorioDeElevacoes.NaTransacao(doc, "Elevações · conferir elevações novas", dados => dados.Conferir(elevacoes));
            return conferidas == 0
                ? ResultadoDeElevacoes.Aviso("Nada mudou", new[] { "A lista foi atualizada." })
                : ResultadoDeElevacoes.Sucesso($"{conferidas} elevação(ões) conferida(s) como de parede");
        }

        /// <summary>O usuário conferiu as novas dizendo que todas são de detalhe (as do nome só conferidas, as outras marcadas).</summary>
        public static ResultadoDeElevacoes ConferirComoDetalhe(Document doc, IReadOnlyCollection<long> elevacoes)
        {
            var vistas = elevacoes.Select(id => doc.GetElement(new ElementId(id))).OfType<ViewSection>().ToList();
            var mudaram = RepositorioDeElevacoes.NaTransacao(doc, "Elevações · conferir como detalhe",
                dados => dados.ConferirComoDetalhe(vistas.Select(vista => (vista.Id.Value, vista.Name))));
            return mudaram == 0
                ? ResultadoDeElevacoes.Aviso("Nada mudou", new[] { "A lista foi atualizada." })
                : ResultadoDeElevacoes.Sucesso($"{mudaram} elevação(ões) conferida(s) como detalhe", new[] { OperacoesDeElevacoes.Resumir(vistas.Select(vista => vista.Name).ToList()) });
        }

        /// <summary>Renomeia a vista de elevação (para entrar ou sair das regras de detalhe pelo nome).</summary>
        public static ResultadoDeElevacoes RenomearElevacao(Document doc, long elevacao, string nome)
        {
            var limpo = nome.Trim();
            if (limpo.Length == 0)
                return ResultadoDeElevacoes.Aviso("Nome vazio", new[] { "Digite o novo nome da elevação." });
            if (doc.GetElement(new ElementId(elevacao)) is not ViewSection vista)
                return ResultadoDeElevacoes.Aviso("A elevação não existe mais", new[] { "A lista foi atualizada." });
            if (new FilteredElementCollector(doc).OfClass(typeof(View)).Cast<View>()
                .Any(outra => outra.Id != vista.Id && string.Equals(outra.Name, limpo, StringComparison.CurrentCultureIgnoreCase)))
                return ResultadoDeElevacoes.Aviso("Nome em uso", new[] { $"Já existe uma vista chamada \"{limpo}\"." });

            var antigo = vista.Name;
            using (var transacao = new Transaction(doc, "Elevações · renomear elevação"))
            {
                transacao.Start();
                vista.Name = limpo;
                transacao.Commit();
            }
            return ResultadoDeElevacoes.Sucesso($"{antigo} → {limpo}");
        }

        /// <summary>Grava as regras de detalhe pelo nome, solta dos conjuntos as elevações que elas passam a pegar e acerta o filtro.</summary>
        public static ResultadoDeElevacoes SalvarRegras(Document doc, IReadOnlyCollection<string> regras)
        {
            var limpas = regras.Select(regra => regra.Trim()).ToList();
            if (RegrasDeDetalhePeloNome.Problema(limpas, PrefixosEmUso(doc, RepositorioDeElevacoes.Carregar(doc))) is { } problema)
                return ResultadoDeElevacoes.Erro("Regras não salvas", new[] { problema });

            RepositorioDeElevacoes.NaTransacao(doc, "Elevações · regras de detalhe", dados =>
            {
                dados.RegrasDeDetalhe = limpas;
                return 0;
            });
            var (soltas, _) = ManterEmDia(doc);
            return soltas.Count == 0
                ? ResultadoDeElevacoes.Sucesso("Regras de detalhe salvas")
                : ResultadoDeElevacoes.Aviso("Regras salvas: elevações viraram detalhe",
                    new[] { $"{OperacoesDeElevacoes.Resumir(soltas)} saíram dos conjuntos (o nome tem um texto das regras). Os conjuntos ficaram sem elevação." });
        }
    }
}
