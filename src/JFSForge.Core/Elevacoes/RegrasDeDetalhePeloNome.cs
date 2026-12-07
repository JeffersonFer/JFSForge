using System.Text.RegularExpressions;

namespace JFSForge.Core.Elevacoes
{
    /// <summary>
    /// Regras que fazem uma elevação ser de detalhe pelo nome: cada regra é um texto; o nome que o contém é de detalhe.
    /// Compara como o filtro "contém" do Revit (que pinta os marcadores): sem diferença de maiúsculas, mas com acentos e
    /// espaços do meio como estão (espaços nas pontas da regra não contam). Ex.: com "detalhe", "01 detalhe" e "Detalhe de
    /// reforços" são; "Detalhé" não; com "det", também "DET-02".
    /// </summary>
    public static class RegrasDeDetalhePeloNome
    {
        public static List<string> DeFabrica() => new() { "detalhe" };

        /// <summary>As regras sem espaços nas pontas e sem as vazias: como o filtro do Revit as usa.</summary>
        public static List<string> Limpas(IEnumerable<string> regras) =>
            regras.Select(regra => regra.Trim()).Where(regra => regra.Length > 0).ToList();

        /// <summary>A primeira regra contida no nome; null se nenhuma (regra vazia não conta).</summary>
        public static string? Regra(IEnumerable<string> regras, string? nome)
        {
            if (string.IsNullOrEmpty(nome))
                return null;
            return regras.FirstOrDefault(regra =>
                regra.Trim() is { Length: > 0 } texto && nome.Contains(texto, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// O que impede gravar as regras; null se estão boas. A lista pode ficar vazia (nenhum detalhe pelo nome). Com os
        /// <paramref name="prefixos"/> das elevações de parede, recusa a regra que pegaria os nomes delas (ver <see cref="PrefixoAtingido"/>).
        /// </summary>
        public static string? Problema(IReadOnlyCollection<string> regras, IEnumerable<string>? prefixos = null)
        {
            if (regras.Any(regra => regra.Trim().Length == 0))
                return "Toda regra precisa de um texto.";
            var repetida = regras.GroupBy(regra => regra.Trim(), StringComparer.OrdinalIgnoreCase).FirstOrDefault(grupo => grupo.Count() > 1);
            if (repetida != null)
                return $"A regra \"{repetida.First().Trim()}\" aparece duas vezes.";

            var listaDePrefixos = prefixos?.ToList() ?? new List<string>();
            foreach (var regra in regras)
                if (PrefixoAtingido(regra, listaDePrefixos) is { } prefixo)
                    return $"A regra \"{regra.Trim()}\" pegaria as elevações de parede com o prefixo \"{prefixo}\" ({prefixo}1, {prefixo}2...), "
                        + "que virariam detalhe e sairiam dos conjuntos. Use um texto que não apareça nesses nomes.";
            return null;
        }

        /// <summary>
        /// O prefixo de elevação de parede cujos nomes (prefixo + número, como o Renumerar dá) conteriam a regra; null se
        /// nenhum. Pega a regra contida no prefixo ("PAR", "AR", "par") e a que é o fim do prefixo seguido de número
        /// ("R1", "PAR12", "3"). Sem diferença de maiúsculas, como o filtro do Revit.
        /// </summary>
        public static string? PrefixoAtingido(string regra, IEnumerable<string> prefixos)
        {
            var texto = regra.Trim();
            if (texto.Length == 0)
                return null;
            var comNumero = Regex.Match(texto, @"^(.*?)[0-9]+$");
            return prefixos.Select(prefixo => prefixo.Trim()).Where(prefixo => prefixo.Length > 0).FirstOrDefault(prefixo =>
                prefixo.Contains(texto, StringComparison.OrdinalIgnoreCase)
                || (comNumero.Success && prefixo.EndsWith(comNumero.Groups[1].Value, StringComparison.OrdinalIgnoreCase)));
        }
    }
}
