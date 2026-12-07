using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using JFSForge.Revit.Commands;

namespace JFSForge.Revit.Services.Elevacoes
{
    /// <summary>
    /// Mantém o filtro vermelho das elevações de detalhe em dia sem esperar o Gerenciador: reage quando uma elevação é
    /// criada ou renomeada, uma planta é criada, ou algo é apagado (com o filtro existindo). O DocumentChanged só olha os
    /// IDs; o trabalho (soltar do conjunto a elevação que virou detalhe pelo nome e criar/aplicar/apagar o filtro) vai num
    /// ExternalEvent, que só abre transação se algo muda. Desfazer/refazer e as transações dele mesmo não disparam.
    /// </summary>
    internal static class VigiaDoFiltroDeDetalhes
    {
        private static readonly SincronizacaoDoFiltro Sincronizacao = new();
        private static ExternalEvent? _evento;

        /// <summary>Acima disto de IDs mudados, não procura elevações (operação grande): fica para o Gerenciador.</summary>
        private const int LimiteDeMudados = 2000;

        public static void Registrar(UIControlledApplication application)
        {
            _evento = ExternalEvent.Create(Sincronizacao);
            application.ControlledApplication.DocumentChanged += AoMudar;
        }

        private static void AoMudar(object? sender, DocumentChangedEventArgs e)
        {
            try
            {
                if (e.Operation != UndoOperation.TransactionCommitted || e.GetDocument() is not { IsFamilyDocument: false } doc)
                    return;
                var nomes = e.GetTransactionNames();
                if (nomes.Contains(OperacoesDeDetalhes.TransacaoDoFiltro) || nomes.Contains(OperacoesDeDetalhes.TransacaoDeSoltarDetalhes)
                    || nomes.Contains(FolhasDeElevacoes.NomeDaTransacao))
                    return;

                if (Interessa(doc, e))
                {
                    Sincronizacao.Documentos.Add(doc);
                    _evento?.Raise();
                }
            }
            catch (Exception)
            {
                // O Gerenciador acerta o filtro quando for aberto.
            }
        }

        private static bool Interessa(Document doc, DocumentChangedEventArgs e)
        {
            var criados = e.GetAddedElementIds();
            var mudados = e.GetModifiedElementIds();
            if (criados.Count + mudados.Count <= LimiteDeMudados
                && criados.Concat(mudados).Any(id => doc.GetElement(id) is ViewSection { ViewType: ViewType.Elevation } or ViewPlan))
                return true;

            // Apagou algo: pode ter sido a última elevação de detalhe (o filtro sai).
            return e.GetDeletedElementIds().Count > 0
                && new FilteredElementCollector(doc).OfClass(typeof(ParameterFilterElement))
                    .Any(filtro => filtro.Name == FiltroDeDetalhes.Nome);
        }
    }

    /// <summary>Solta as elevações que viraram detalhe pelo nome e acerta o filtro (documento ativo).</summary>
    internal sealed class SincronizacaoDoFiltro : IExternalEventHandler
    {
        public HashSet<Document> Documentos { get; } = new();

        public void Execute(UIApplication app)
        {
            var documentos = Documentos.ToList();
            Documentos.Clear();
            if (app.ActiveUIDocument?.Document is not { } ativo || !documentos.Any(doc => doc.IsValidObject && doc.Equals(ativo)))
                return;

            try
            {
                OperacoesDeDetalhes.ManterEmDia(ativo);
            }
            catch (Exception)
            {
                // Modelo em edição ou só leitura: o Gerenciador tenta de novo.
            }
            GerenciadorDeElevacoesCommand.AtualizarJanelaAberta();
        }

        public string GetName() => OperacoesDeDetalhes.TransacaoDoFiltro;
    }
}
