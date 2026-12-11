using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;

namespace JFSForge.Revit.Services.Agrupador
{
    /// <summary>
    /// O botão do editor de grupos só acende com o Agrupador avançado ligado no projeto ativo (decisão 09/12): é o
    /// "Ligar" que confere os pré-requisitos (G2), então o editor nunca abre num projeto que não passou por ele.
    /// Com o editor aberto o botão fica sempre ativo (é o interruptor de Sair).
    /// O Revit pergunta a cada mudança de seleção/vista: a resposta fica em cache por projeto e é descartada quando
    /// o projeto muda (inclusive desfazer/refazer do "ligar") ou fecha.
    /// </summary>
    public sealed class DisponibilidadeDoEditor : IExternalCommandAvailability
    {
        private static readonly List<(Document Documento, bool Ligado)> Cache = new();

        public bool IsCommandAvailable(UIApplication applicationData, CategorySet selectedCategories)
        {
            if (SessaoDeEdicao.Ativa != null)
                return true;
            var documento = applicationData.ActiveUIDocument?.Document;
            if (documento == null || documento.IsFamilyDocument)
                return false;
            try
            {
                lock (Cache)
                {
                    foreach (var (guardado, ligado) in Cache)
                        if (guardado.IsValidObject && guardado.Equals(documento))
                            return ligado;
                    var estado = RepositorioDoAgrupador.EstaLigado(documento);
                    Cache.Add((documento, estado));
                    return estado;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static void Registrar(UIControlledApplication application)
        {
            application.ControlledApplication.DocumentChanged += (_, e) => Esquecer(e.GetDocument());
            application.ControlledApplication.DocumentClosing += (_, e) => Esquecer(e.Document);
        }

        private static void Esquecer(Document? documento)
        {
            lock (Cache)
                Cache.RemoveAll(c => !c.Documento.IsValidObject || documento == null || c.Documento.Equals(documento));
        }
    }
}
