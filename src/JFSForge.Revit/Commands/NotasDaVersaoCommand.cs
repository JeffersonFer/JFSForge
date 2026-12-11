using Autodesk.Revit.Attributes;
using Autodesk.Revit.UI;
using JFSForge.Revit.Application;
using System.Reflection;

namespace JFSForge.Revit.Commands
{
    [Transaction(TransactionMode.Manual)]
    public class NotasDaVersaoCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, Autodesk.Revit.DB.ElementSet elements)
        {
            //Controle de expiração
            if (!ControleExpiracao.EstaValido())
            {
                TaskDialog.Show("JFS Forge - Versão Expirada", ControleExpiracao.ObterMensagemExpiracao());
                return Result.Failed;
            }

            var versao = Assembly.GetExecutingAssembly().GetName().Version;
            var versaoFormatada = $"{versao.Major}.{versao.Minor}.{versao.Build}";

            TaskDialog.Show(
                 "JFS Forge - Notas da Versão",
                 $"Versão {versaoFormatada}\n\n" +
                 "Novidades:\n" +
                 "• Primeira e segunda fiada: lançamento automático dos blocos, com portas e janelas, Completar fiadas e Edição parede por parede\n" +
                 "• Lançamento em botões: 1ª+2ª, só 1ª e só 2ª — cada um pela parede inicial, pela ordem ou todas juntas\n" +
                 "• Novo 1ª + 2ª automático: lança grupo a grupo, seguindo os blocos em volta, e replica nas cópias na hora (um Ctrl+Z desfaz tudo)\n" +
                 "• 2ª fiada com portas e janelas sem junta a prumo: a defasagem dos blocos vence o ajuste no batente\n" +
                 "• Novo Agrupador avançado e Editor de grupos: paredes iguais compartilham o mesmo trabalho, com espelhadas e divergentes apontadas\n" +
                 "• Novo Níveis de Pisos e Vigas (JFS-Concreto): agrupa pela cota de topo, cota um representante de cada nível, filtro colorido e legenda\n" +
                 "• Substituições revisáveis ao final do lançamento: 34+19 vira 54 e 39+19 vira 54+4\n" +
                 "• Blocos em uso por peça, separados entre nós e pontas soltas (nas configurações)\n" +
                 "• Nova janela Acompanhar: quantitativo de blocos ao longo do tempo (registros com data e hora) e taxas de alvenaria (aço e graute por m²)\n" +
                 "• Nova janela Armador de Paredes: aço horizontal por casos (cintas, vergas, contravergas e lintel), emendas com transpasse e limpeza das armações\n" +
                 "• Aço horizontal diferenciado por Ø; barra dupla conta 2 na quantidade\n" +
                 "• Criador de elevações: paredes inclinadas, elevações de detalhe pelo nome e montagem automática das folhas\n" +
                 "• Restaurar padrões por tela em Avançado\n" +
                 "• Correção: paredes desenhadas pela face agora lançam e limpam corretamente\n" +
                 "• Aplicador de tags com botão Ligar/Desligar todas" +
                 $"\n\nEsta versão é válida até {ControleExpiracao.DataExpiracao:dd/MM/yyyy}."
            );

            return Result.Succeeded;
        }
    }

}
