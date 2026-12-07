using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Core.Elevacoes;

namespace JFSForge.Revit.Services.Elevacoes
{
    /// <summary>
    /// Folhas de elevações para o Gerenciador: a situação (com o bloqueio das etapas), escolher a folha inicial, gravar
    /// margens e espaçamento, e organizar — primeiro a prévia (para a pergunta), depois de verdade.
    /// </summary>
    internal static class OperacoesDeFolhas
    {
        /// <summary>A situação das folhas; o Organizar também espera as etapas (até o Renumerar) estarem livres.</summary>
        public static SituacaoDasFolhas Situacao(Document doc, DadosDasElevacoes dados) =>
            FolhasDeElevacoes.Situacao(doc, dados, BloqueioDasEtapas(GestaoDeElevacoes.Bloqueios(doc, dados).Renumerar));

        /// <summary>O bloqueio do Renumerar, dito para as folhas (a numeração precisa estar fechada).</summary>
        public static string? BloqueioDasEtapas(string? bloqueioDeRenumerar) =>
            bloqueioDeRenumerar is { } bloqueio ? $"Antes das folhas: {bloqueio}" : null;

        public static ResultadoDeElevacoes? EscolherFolhaInicial(Document doc, long folha)
        {
            if (doc.GetElement(new ElementId(folha)) is not ViewSheet escolhida)
                return ResultadoDeElevacoes.Aviso("A folha não existe mais", new[] { "A lista foi atualizada." });
            RepositorioDeElevacoes.NaTransacao(doc, "Elevações · folha inicial", dados =>
            {
                dados.Folhas.FolhaInicial = escolhida.Id.Value;
                return 0;
            });
            return null;
        }

        public static ResultadoDeElevacoes? SalvarConfiguracao(Document doc, ConfiguracaoDasFolhas configuracao)
        {
            if (configuracao.Problema() is { } problema)
                return ResultadoDeElevacoes.Erro("Configuração das folhas não salva", new[] { problema });
            RepositorioDeElevacoes.NaTransacao(doc, "Elevações · medidas das folhas", dados =>
            {
                configuracao.FolhaInicial = dados.Folhas.FolhaInicial;
                configuracao.Formatos = dados.Folhas.Formatos;
                dados.Folhas = configuracao;
                return 0;
            });
            return null;
        }

        /// <summary>Inclui um tipo de carimbo nos formatos que o Organizar pode usar, já medido (numa folha provisória).</summary>
        public static ResultadoDeElevacoes? IncluirFormato(Document doc, long formato)
        {
            if (doc.GetElement(new ElementId(formato)) is not FamilySymbol tipo || tipo.Category?.BuiltInCategory != BuiltInCategory.OST_TitleBlocks)
                return ResultadoDeElevacoes.Aviso("O carimbo não existe mais", new[] { "A lista foi atualizada." });
            if (RepositorioDeElevacoes.Carregar(doc).Folhas.Formatos.Any(incluido => incluido.Id == formato))
                return null;

            (double LarguraCm, double AlturaCm)? medida;
            using (var transacao = new Transaction(doc, "Elevações · medir formato"))
            {
                transacao.Start();
                medida = FolhasDeElevacoes.MedirFormato(doc, tipo);
                transacao.RollBack();
            }
            if (medida is not { } tamanho)
                return ResultadoDeElevacoes.Aviso("Formato não incluído", new[] { $"{FolhasDeElevacoes.NomeDoFormato(tipo)}: o carimbo não tem tamanho." });

            RepositorioDeElevacoes.NaTransacao(doc, "Elevações · incluir formato de folha", dados =>
            {
                dados.Folhas.Formatos.Add(new FormatoDeFolha { Id = formato, LarguraCm = Math.Round(tamanho.LarguraCm, 2), AlturaCm = Math.Round(tamanho.AlturaCm, 2) });
                return 0;
            });
            return null;
        }

        public static ResultadoDeElevacoes? ExcluirFormato(Document doc, long formato)
        {
            RepositorioDeElevacoes.NaTransacao(doc, "Elevações · excluir formato de folha", dados => dados.Folhas.Formatos.RemoveAll(incluido => incluido.Id == formato));
            return null;
        }

        /// <summary>A prévia do Organizar (nada muda no modelo), ou o bloqueio.</summary>
        public static (PlanoDasFolhas? Plano, string? Bloqueio) Previa(UIDocument uidoc)
        {
            var doc = uidoc.Document;
            var dados = RepositorioDeElevacoes.Carregar(doc);
            var situacao = Situacao(doc, dados);
            if (situacao.Bloqueio != null)
                return (null, situacao.Bloqueio);
            IrParaAInicial(uidoc, situacao);
            return (FolhasDeElevacoes.Organizar(doc, dados, situacao, aplicar: false), null);
        }

        /// <summary>Organiza de verdade (refaz com o modelo de agora, como na prévia).</summary>
        public static ResultadoDeElevacoes Organizar(UIDocument uidoc)
        {
            var doc = uidoc.Document;
            var dados = RepositorioDeElevacoes.Carregar(doc);
            var situacao = Situacao(doc, dados);
            if (situacao.Bloqueio != null)
                return ResultadoDeElevacoes.Aviso("Folhas não organizadas", new[] { situacao.Bloqueio });
            IrParaAInicial(uidoc, situacao);

            var plano = FolhasDeElevacoes.Organizar(doc, dados, situacao, aplicar: true);
            var detalhes = plano.Folhas.Select(folha => $"{folha.Folha} ({folha.Formato}{(folha.Nova ? ", nova" : "")}): {OperacoesDeElevacoes.Resumir(folha.Elevacoes)}")
                .Concat(plano.Apagadas.Select(folha => $"{folha}: apagada (ficou vazia)"))
                .Concat(plano.Avisos)
                .ToList();
            return ResultadoDeElevacoes.SucessoOuAviso(plano.Avisos.Count > 0, $"{plano.Folhas.Count} folha(s) de elevações organizada(s)", detalhes);
        }

        /// <summary>
        /// Uma folha aberta não pode ser apagada: abre a folha inicial (que nunca é apagada) e fecha as outras folhas
        /// gerenciadas que estiverem abertas. Fora de transação (o Revit não troca de vista no meio de uma).
        /// </summary>
        private static void IrParaAInicial(UIDocument uidoc, SituacaoDasFolhas situacao)
        {
            var inicial = situacao.Inicial!;
            if (uidoc.ActiveView.Id != inicial.Id)
                uidoc.ActiveView = inicial;
            var gerenciadas = situacao.Gerenciadas.Select(folha => folha.Id).Where(id => id != inicial.Id).ToHashSet();
            foreach (var aberta in uidoc.GetOpenUIViews().Where(aberta => gerenciadas.Contains(aberta.ViewId)))
                aberta.Close();
        }

        /// <summary>As linhas da pergunta: o que cada folha recebe, as criadas e apagadas, os avisos.</summary>
        public static List<string> LinhasDaPergunta(PlanoDasFolhas plano) =>
            plano.Folhas.Select(folha => $"{folha.Folha} — {folha.Formato}{(folha.Nova ? ", nova" : "")}: {OperacoesDeElevacoes.Resumir(folha.Elevacoes)}")
                .Concat(plano.Apagadas.Select(folha => $"{folha} — apagada: fica vazia"))
                .Concat(plano.Avisos.Select(aviso => $"Atenção — {aviso}"))
                .ToList();
    }
}
