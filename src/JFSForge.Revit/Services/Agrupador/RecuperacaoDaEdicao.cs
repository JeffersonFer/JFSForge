using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;

namespace JFSForge.Revit.Services.Agrupador
{
    /// <summary>
    /// G11.6: se o Revit caiu (ou o projeto fechou) no meio do modo de edição, o registro "edição em andamento" ficou no
    /// projeto. Ao abrir, despina só o que o agrupador tinha pinado, apaga o registro e avisa. As edições feitas na
    /// mestra ficam como estão (não foram replicadas).
    /// </summary>
    internal static class RecuperacaoDaEdicao
    {
        public static void Registrar(UIControlledApplication application) =>
            application.ControlledApplication.DocumentOpened += AoAbrir;

        private static void AoAbrir(object? sender, DocumentOpenedEventArgs e)
        {
            try
            {
                var documento = e.Document;
                if (documento == null || documento.IsFamilyDocument || documento.IsReadOnly)
                    return;
                var dados = RepositorioDoAgrupador.Carregar(documento);
                if (dados.EdicaoEmAndamento is not { } edicao)
                    return;

                using (var transacao = new Transaction(documento, $"{SessaoDeEdicao.Prefixo} limpar edição interrompida"))
                {
                    transacao.Start();
                    foreach (var uniqueId in edicao.PinadosPeloAgrupador)
                        if (documento.GetElement(uniqueId) is { Pinned: true } elemento)
                            elemento.Pinned = false;
                    dados.EdicaoEmAndamento = null;
                    RepositorioDoAgrupador.Gravar(documento, dados);
                    transacao.Commit();
                }

                TaskDialog.Show("Agrupador avançado",
                    "Uma edição de grupo foi interrompida (o Revit fechou no meio). Os membros foram despinados; as " +
                    "alterações da mestra ficaram, mas não foram replicadas. Abra a edição do grupo e confirme para replicar.");
            }
            catch (Exception)
            {
                // Sem limpeza agora: o registro continua e a próxima abertura tenta de novo.
            }
        }
    }
}
