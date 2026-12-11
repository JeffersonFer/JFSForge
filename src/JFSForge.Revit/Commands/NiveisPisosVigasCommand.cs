using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Revit.Application;
using JFSForge.Revit.ExternalEventHandlers;
using JFSForge.UI.Windows;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// "Níveis de pisos e vigas" (JFS-Concreto): agrupa pisos e vigas pela cota de topo (medida do ponto base, do
    /// ponto de levantamento ou da origem interna), põe uma cota de nível num representante de cada nível na planta
    /// ativa, cria um filtro colorido por nível e a legenda. Configuração guardada no projeto. O trabalho fica em
    /// Services/Niveis; a ponte com a janela, no NiveisPisosVigasHandler.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    public class NiveisPisosVigasCommand : IExternalCommand
    {
        private static readonly JanelaUnica<NiveisPisosVigasHandler> Janela = new("os Níveis de pisos e vigas");

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements) =>
            Janela.Mostrar(commandData, ref message, (dono, handler, evento) =>
            {
                var janela = new ReactWindow("index.html#/niveis-pisos-vigas", largura: 900, altura: 700, tamanhoFixo: false, donoHandle: dono);
                janela.MensagemRecebida += mensagemJson =>
                {
                    handler.Preparar(mensagemJson);
                    evento.Raise();
                };
                return janela;
            });
    }
}
