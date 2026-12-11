using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Revit.Services.ArmadorDeParedes;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>
    /// Fiadas mudaram → aço limpo (docs/aco-no-agrupador.md). Quando a 1ª/2ª ou as fiadas de cima de uma parede armada são
    /// refeitas, o aço horizontal dela não vale mais (as canaletas mudaram): sai, a parede volta para a etapa armar e ganha
    /// o alerta coral "aço limpo" na colmeia até ser armada de novo. Abre a própria transação (a do Limpador).
    /// </summary>
    internal static class AcoPelasFiadas
    {
        /// <param name="oQueMudou">Para o balão, ex.: "a 1ª/2ª fiada foi refeita".</param>
        /// <param name="avisar">Para onde vão os erros (o editor junta no relatório do OK; as ferramentas mostram).</param>
        public static void Limpar(UIApplication aplicacao, Document documento, IEnumerable<Wall> paredes, string oQueMudou, Action<string> avisar)
        {
            try
            {
                var lista = paredes.Where(p => p.IsValidObject).GroupBy(p => p.Id).Select(g => g.First()).ToList();
                if (lista.Count == 0)
                    return;
                var porDono = DonoDoAco.PorDono(documento);
                var armadas = lista.Where(p => LimpadorDeParedes.AcosDaParede(documento, p, porDono).Count > 0).ToList();
                if (armadas.Count == 0)
                    return;

                var resultado = LimpadorDeParedes.Limpar(documento, armadas);
                var limpas = armadas.Where(p => !resultado.Impedidas.Contains(p.Id)).ToList();
                AvisosDasParedes.Sinalizar(aplicacao, documento, TipoDeAviso.Armar, limpas.Select(p => (p,
                    $"{Maiuscula(oQueMudou)} e o aço horizontal desta parede foi apagado (as canaletas mudaram). Arme de novo.")));
                if (resultado.Erros.Count > 0)
                    avisar(string.Join("\n", resultado.Erros));
            }
            catch (Exception erro)
            {
                avisar($"O aço das paredes não pôde ser limpo: {erro.Message}\n" +
                    "As fiadas mudaram; limpe e arme de novo pelo Armador.");
            }
        }

        /// <summary>Paredes armadas (pelo Armador ou pela replicação do editor): o aviso "aço limpo" delas sai.</summary>
        public static void Armadas(Document documento, IEnumerable<Wall> paredes) =>
            AvisosDasParedes.Resolver(documento, paredes, TipoDeAviso.Armar);

        private static string Maiuscula(string texto) => texto.Length == 0 ? texto : char.ToUpperInvariant(texto[0]) + texto[1..];
    }
}
