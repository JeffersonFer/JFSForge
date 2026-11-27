using Autodesk.Revit.DB;
using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>
    /// Pinta de vermelho, na vista ativa (Sobrepor gráficos na vista › Por elemento), as paredes que fecharam com juntas
    /// variáveis (fora do módulo), para o usuário enxergar onde o projeto não está modulado.
    /// Deve ser chamado dentro de uma transação aberta.
    /// </summary>
    internal static class MarcadorDeParedesForaDoModulo
    {
        private static readonly Color Vermelho = new(255, 0, 0);

        /// <summary>
        /// Marca as paredes processadas fora do módulo e desmarca as processadas que agora fecham no módulo
        /// (só se a marca for a nossa — vermelho —, para não apagar sobreposições que o usuário fez).
        /// Devolve false se a vista não aceita sobreposição de gráficos.
        /// </summary>
        /// <param name="desmarcarAsQueFecham">
        /// true (1ª fiada) = tira a marca das processadas que agora fecham; false (2ª fiada) = só acrescenta marcas, porque a
        /// parede pode estar vermelha por causa da 1ª.
        /// </param>
        public static bool Marcar(Document documento, View vista, IEnumerable<ParedeLida> processadas,
                                  IReadOnlyDictionary<string, List<TrechoComJuntaVariavel>> foraDoModulo, bool desmarcarAsQueFecham = true)
        {
            if (!vista.AreGraphicsOverridesAllowed())
                return false;

            var sobreposicaoVermelha = SobreposicaoVermelha(documento);

            foreach (var parede in processadas)
            {
                var idDaParede = parede.Parede.Id;

                if (foraDoModulo.ContainsKey(parede.Eixo.Id))
                {
                    vista.SetElementOverrides(idDaParede, sobreposicaoVermelha);
                }
                else if (desmarcarAsQueFecham && EhNossaMarca(vista.GetElementOverrides(idDaParede)))
                {
                    vista.SetElementOverrides(idDaParede, new OverrideGraphicSettings());
                }
            }

            return true;
        }

        /// <summary>Tira a nossa marca vermelha das paredes (só se for a nossa). Usado pelo Limpar parede.</summary>
        public static void Desmarcar(View vista, IEnumerable<ParedeLida> paredes)
        {
            if (!vista.AreGraphicsOverridesAllowed())
                return;

            foreach (var parede in paredes)
                if (EhNossaMarca(vista.GetElementOverrides(parede.Parede.Id)))
                    vista.SetElementOverrides(parede.Parede.Id, new OverrideGraphicSettings());
        }

        private static OverrideGraphicSettings SobreposicaoVermelha(Document documento)
        {
            var sobreposicao = new OverrideGraphicSettings()
                .SetProjectionLineColor(Vermelho)
                .SetCutLineColor(Vermelho);

            var preenchimentoSolido = new FilteredElementCollector(documento)
                .OfClass(typeof(FillPatternElement))
                .Cast<FillPatternElement>()
                .FirstOrDefault(padrao => padrao.GetFillPattern().IsSolidFill);

            if (preenchimentoSolido != null)
            {
                sobreposicao
                    .SetSurfaceForegroundPatternId(preenchimentoSolido.Id)
                    .SetSurfaceForegroundPatternColor(Vermelho)
                    .SetCutForegroundPatternId(preenchimentoSolido.Id)
                    .SetCutForegroundPatternColor(Vermelho);
            }

            return sobreposicao;
        }

        private static bool EhNossaMarca(OverrideGraphicSettings sobreposicao)
        {
            var cor = sobreposicao.CutLineColor;
            return cor.IsValid && cor.Red == Vermelho.Red && cor.Green == Vermelho.Green && cor.Blue == Vermelho.Blue;
        }
    }
}
