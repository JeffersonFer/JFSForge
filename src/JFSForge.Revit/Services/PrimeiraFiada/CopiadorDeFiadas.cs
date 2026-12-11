using Autodesk.Revit.DB;
using JFSForge.Revit.Services.Elevacoes;
using JFSForge.Core.PrimeiraFiada.Completar;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>Parâmetros das famílias de bloco usados pela fiada especial (D19). Nome novo no template? Muda aqui.</summary>
    internal static class ParametrosDoBloco
    {
        /// <summary>Sim/não: o bloco é o bloco especial de 11 cm da indústria.</summary>
        public const string BlocoDe11 = "BLOCO11";

        /// <summary>Alturas do bloco e das canaletas (comprimento), preenchidas com a altura do bloco de ajuste.</summary>
        public static readonly string[] AlturasDoBlocoDeAjuste = { "SP_H_CANALETA", "SP_H_CANALETA2", "SP_H_BLOCO" };
    }

    /// <summary>
    /// Copia as fiadas para cima (D19): cada fiada planejada é uma cópia da 1ª (ímpares) ou da 2ª (pares) do modelo,
    /// deslocada na vertical; na fiada especial, os blocos recebem BLOCO11 ou a altura do bloco de ajuste.
    /// Deve ser chamado dentro de uma transação aberta.
    /// </summary>
    internal static class CopiadorDeFiadas
    {
        public sealed record Resultado(int BlocosCriados, List<string> Avisos, IReadOnlyDictionary<int, IReadOnlyList<ElementId>> BlocosPorFiada);

        /// <param name="blocosDaPrimeira">Ids dos blocos da 1ª fiada da parede.</param>
        /// <param name="blocosDaSegunda">Ids dos blocos da 2ª fiada da parede.</param>
        /// <param name="fiadas">Fiadas planejadas (a 1ª e a 2ª, que já existem, são puladas).</param>
        public static Resultado Copiar(Document documento, string paredeId, IReadOnlyList<ElementId> blocosDaPrimeira, IReadOnlyList<ElementId> blocosDaSegunda,
                                       IReadOnlyList<FiadaPlanejada> fiadas, double alturaDaFiadaCm)
        {
            var avisos = new List<string>();
            var criados = 0;
            var blocosPorFiada = new Dictionary<int, IReadOnlyList<ElementId>>();

            foreach (var fiada in fiadas.Where(fiada => fiada.Numero >= 3))
            {
                var origem = fiada.PadraoCopiado == 1 ? blocosDaPrimeira : blocosDaSegunda;
                if (origem.Count == 0)
                    continue;

                var baseDaOrigemCm = (fiada.PadraoCopiado - 1) * alturaDaFiadaCm;
                var deslocamento = new XYZ(0, 0, LeitorDeParedes.EmUnidadesInternas(fiada.BaseCm - baseDaOrigemCm));
                var copias = ElementTransformUtils.CopyElements(documento, origem.ToList(), deslocamento);
                criados += copias.Count;
                blocosPorFiada[fiada.Numero] = copias.ToList();

                if (fiada.Especial != null)
                    MarcarFiadaEspecial(documento, copias, fiada.Especial, paredeId, fiada.Numero, avisos);
            }

            return new Resultado(criados, avisos, blocosPorFiada);
        }

        private static void MarcarFiadaEspecial(Document documento, ICollection<ElementId> blocos, FiadaEspecial especial, string paredeId, int numero, List<string> avisos)
        {
            var semParametro = new HashSet<string>();

            foreach (var id in blocos)
            {
                if (documento.GetElement(id) is not FamilyInstance bloco)
                    continue;

                if (especial.EhBlocoDe11)
                {
                    if (!Preencher(bloco, ParametrosDoBloco.BlocoDe11, parametro => parametro.Set(1)))
                        semParametro.Add(ParametrosDoBloco.BlocoDe11);
                    continue;
                }

                var altura = LeitorDeParedes.EmUnidadesInternas(especial.AlturaDoBlocoCm);
                foreach (var nome in ParametrosDoBloco.AlturasDoBlocoDeAjuste)
                    if (!Preencher(bloco, nome, parametro => parametro.Set(altura)))
                        semParametro.Add(nome);
            }

            if (semParametro.Count > 0)
                avisos.Add($"{NomesDasParedes.De(documento, paredeId)}, {numero}ª fiada (especial): família sem o parâmetro {string.Join(", ", semParametro)} (ou só leitura); bloco não ajustado.");
        }

        /// <summary>Preenche o parâmetro de instância (ou, se não houver, de tipo não é mexido). False se não existe ou é só leitura.</summary>
        private static bool Preencher(FamilyInstance bloco, string nome, Func<Parameter, bool> preencher)
        {
            var parametro = bloco.LookupParameter(nome);
            return parametro is { IsReadOnly: false } && preencher(parametro);
        }
    }
}
