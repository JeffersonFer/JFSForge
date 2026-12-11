using Autodesk.Revit.DB;
using JFSForge.Revit.Services.Elevacoes;
using Autodesk.Revit.UI;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>
    /// D4: para cada parede selecionada que já tem blocos na fiada em questão, centraliza a vista, destaca a parede
    /// (seleção — nada é gravado no modelo) e pergunta: Processar / Pular / Processar todas as restantes / Pular todas as
    /// restantes. Todas as perguntas acontecem antes do cálculo. Usado pelos comandos de 1ª e de 2ª fiada.
    /// </summary>
    internal static class PerguntaDeParedeComBlocos
    {
        /// <param name="nomeDaFiada">Ex.: "1ª fiada", "2ª fiada".</param>
        /// <param name="quantidadeDeBlocosPorParede">Paredes que já têm blocos nessa fiada → quantos.</param>
        /// <returns>Ids das paredes puladas.</returns>
        public static IReadOnlySet<string> Perguntar(
            UIDocument documentoDaInterface, IReadOnlyList<ParedeLida> paredes, string nomeDaFiada,
            IReadOnlyDictionary<string, int> quantidadeDeBlocosPorParede, out bool cancelado)
        {
            cancelado = false;
            var puladas = new HashSet<string>();
            var comBlocos = paredes.Where(parede => quantidadeDeBlocosPorParede.ContainsKey(parede.Eixo.Id)).ToList();
            if (comBlocos.Count == 0)
                return puladas;

            var selecaoOriginal = documentoDaInterface.Selection.GetElementIds();
            bool? respostaParaAsRestantes = null; // true = processar todas; false = pular todas

            try
            {
                for (var indice = 0; indice < comBlocos.Count; indice++)
                {
                    var parede = comBlocos[indice];

                    if (respostaParaAsRestantes.HasValue)
                    {
                        if (!respostaParaAsRestantes.Value)
                            puladas.Add(parede.Eixo.Id);
                        continue;
                    }

                    documentoDaInterface.ShowElements(parede.Parede.Id);
                    documentoDaInterface.Selection.SetElementIds(new List<ElementId> { parede.Parede.Id });
                    documentoDaInterface.RefreshActiveView();

                    var janela = new TaskDialog($"{nomeDaFiada} — parede com blocos")
                    {
                        MainInstruction = $"{NomesDasParedes.De(documentoDaInterface.Document, parede.Eixo.Id)} (destacada) já tem {nomeDaFiada} ({quantidadeDeBlocosPorParede[parede.Eixo.Id]} blocos).",
                        MainContent = $"Parede {indice + 1} de {comBlocos.Count} com blocos.\n\n" +
                                      $"Processar: apaga a {nomeDaFiada} dela e lança de novo.\n" +
                                      "Pular: mantém os blocos; ela entra como vizinha (os blocos dela mandam nos encontros).",
                        CommonButtons = TaskDialogCommonButtons.Cancel,
                    };
                    janela.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Processar esta parede");
                    janela.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, "Pular esta parede");
                    if (comBlocos.Count - indice > 1)
                    {
                        janela.AddCommandLink(TaskDialogCommandLinkId.CommandLink3, "Processar esta e todas as restantes");
                        janela.AddCommandLink(TaskDialogCommandLinkId.CommandLink4, "Pular esta e todas as restantes");
                    }

                    switch (janela.Show())
                    {
                        case TaskDialogResult.CommandLink1:
                            break;
                        case TaskDialogResult.CommandLink2:
                            puladas.Add(parede.Eixo.Id);
                            break;
                        case TaskDialogResult.CommandLink3:
                            respostaParaAsRestantes = true;
                            break;
                        case TaskDialogResult.CommandLink4:
                            respostaParaAsRestantes = false;
                            puladas.Add(parede.Eixo.Id);
                            break;
                        default:
                            cancelado = true;
                            return puladas;
                    }
                }
            }
            finally
            {
                documentoDaInterface.Selection.SetElementIds(selecaoOriginal);
            }

            return puladas;
        }
    }
}
