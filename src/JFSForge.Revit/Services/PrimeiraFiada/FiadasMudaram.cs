using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>
    /// Ponto único que as ferramentas de fiadas chamam depois do commit delas, dizendo só o que mudou. Quem decide o que
    /// vem depois é daqui (as ferramentas não conhecem o aço nem o autocompletar):
    /// - qualquer mudança nas fiadas limpa o aço das paredes armadas, com alerta (docs/aco-no-agrupador.md);
    /// - 1ª e 2ª prontas: o autocompletar completa as que batem e sinaliza as outras (docs/autocompletar.md).
    /// Nunca derruba a ferramenta: um erro vira aviso.
    /// </summary>
    internal static class FiadasMudaram
    {
        /// <summary>Só a 1ª fiada foi refeita (sem a 2ª não há o que completar).</summary>
        public static void Primeira(UIApplication aplicacao, Document documento, IEnumerable<Wall> paredes, Action<string>? avisar = null) =>
            AcoPelasFiadas.Limpar(aplicacao, documento, paredes, "a 1ª fiada foi refeita", avisar ?? Mostrar);

        /// <summary>A 1ª/2ª foi refeita (2ª fiada, 1ª + 2ª, edição de nós, cadeia do editor): limpa o aço e autocompleta.</summary>
        public static void PrimeiraESegunda(UIApplication aplicacao, Document documento, IEnumerable<Wall> paredes, Action<string>? avisar = null)
        {
            avisar ??= Mostrar;
            var tocadas = paredes.ToList();
            AcoPelasFiadas.Limpar(aplicacao, documento, tocadas, "a 1ª/2ª fiada foi refeita", avisar);
            try
            {
                var resultado = AutocompletarFiadas.Rodar(documento, tocadas);
                AvisosDasParedes.Registrar(aplicacao, documento, resultado);
                if (resultado?.Avisos.Count > 0)
                    avisar(string.Join("\n", resultado.Avisos.Distinct()));
            }
            catch (Exception erro)
            {
                avisar($"O autocompletar não rodou: {erro.Message}\nAs fiadas ficaram como estavam; complete à mão.");
            }
        }

        /// <summary>As fiadas de cima foram refeitas (Completar à mão): as canaletas mudaram, o aço sai.</summary>
        public static void DeCima(UIApplication aplicacao, Document documento, IEnumerable<Wall> paredes, Action<string>? avisar = null) =>
            AcoPelasFiadas.Limpar(aplicacao, documento, paredes, "as fiadas de cima foram refeitas pelo Completar", avisar ?? Mostrar);

        private static void Mostrar(string texto) => TaskDialog.Show("Fiadas", texto);
    }
}
