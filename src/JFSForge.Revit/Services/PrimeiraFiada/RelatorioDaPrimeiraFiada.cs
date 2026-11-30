using System.Text;
using JFSForge.Core.PrimeiraFiada.Aberturas;
using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>Texto do relatório do comando de 1ª fiada (o que foi lido, o que foi planejado, avisos).</summary>
    internal static class RelatorioDaPrimeiraFiada
    {
        public static string Resumo(PlanoDaPrimeiraFiada plano, IReadOnlyList<ParedeLida> processadas, IReadOnlyList<ParedeLida> vizinhas, IReadOnlyList<string> avisosDaLeitura)
        {
            var completas = plano.Linhas.Count(linha => linha.PrimeiraFiada.Completa);
            var segundasCompletas = plano.Linhas.Count(linha => linha.SegundaFiadaPrevista.Completa);
            var quantidadeDePecas = plano.Linhas.Sum(linha => linha.PrimeiraFiada.Pecas.Count);
            var quantidadeDeAvisos = avisosDaLeitura.Count + plano.Avisos.Count + plano.Linhas.Sum(linha => linha.SegundaFiadaPrevista.Avisos.Count);
            var idsProcessados = processadas.Select(parede => parede.Eixo.Id).ToHashSet();
            var paredesForaDoModulo = plano.JuntasVariaveisPorParede().Keys.Count(idsProcessados.Contains);

            return $"Paredes processadas: {processadas.Count} | vizinhas consideradas: {vizinhas.Count} | " +
                   $"aberturas: {processadas.Sum(parede => parede.Eixo.Aberturas.Count)}\n" +
                   $"Linhas de modulação: {plano.Linhas.Count} | completas: 1ª fiada {completas}, 2ª prevista {segundasCompletas} | peças na 1ª fiada: {quantidadeDePecas}\n" +
                   $"Paredes fora do módulo (juntas variáveis, ficam vermelhas ao lançar): {paredesForaDoModulo}\n" +
                   $"Desvios da regra de quem passa: {plano.Desvios.Count} | avisos: {quantidadeDeAvisos}\n" +
                   $"Tempo de cálculo: {plano.Tempo.TotalMilliseconds:0} ms";
        }

        public static string Detalhes(PlanoDaPrimeiraFiada plano, IReadOnlyList<ParedeLida> processadas, IReadOnlyList<ParedeLida> vizinhas, IReadOnlyList<string> avisosDaLeitura,
                                      double alturaDaFiadaCm, IReadOnlySet<int>? encontrosDecididosPorBlocos = null)
        {
            var texto = new StringBuilder();

            texto.AppendLine("PAREDES PROCESSADAS (eixo do núcleo, cm)");
            foreach (var parede in processadas)
                texto.AppendLine($"  {DescricaoDoEixo(parede)}");

            texto.AppendLine();
            texto.AppendLine("ABERTURAS (batentes medidos no eixo a partir do início da parede; alturas a partir da base da parede, cm)");
            var aberturas = processadas.SelectMany(parede => parede.Eixo.Aberturas.Select(abertura => (parede, abertura))).ToList();
            if (aberturas.Count == 0)
                texto.AppendLine("  nenhuma");
            foreach (var (parede, abertura) in aberturas)
                texto.AppendLine($"  {DescricaoDaAbertura(parede, abertura, alturaDaFiadaCm)}");

            texto.AppendLine();
            texto.AppendLine("VIZINHAS (entram nos encontros, não recebem blocos)");
            if (vizinhas.Count == 0)
                texto.AppendLine("  nenhuma");
            foreach (var parede in vizinhas)
                texto.AppendLine($"  {DescricaoDoEixo(parede)}");

            texto.AppendLine();
            texto.AppendLine("ENCONTROS");
            foreach (var no in plano.Grafo.Nos.Where(no => no.Bracos.Count > 1))
            {
                var quemPassa = plano.QuemPassa.TryGetValue(no.Id, out var paredesQuePassam) ? string.Join(" + ", paredesQuePassam) : "—";
                var origemDaDecisao = encontrosDecididosPorBlocos?.Contains(no.Id) == true ? " (pelos blocos existentes)" : "";
                texto.AppendLine($"  {no.Tipo} em {no.Posicao}: paredes {string.Join(", ", no.Bracos.Select(braco => braco.ParedeId).Distinct())} | passa: {quemPassa}{origemDaDecisao}");
            }

            texto.AppendLine();
            texto.AppendLine("MODULAÇÃO (comprimentos das peças, cm)");
            foreach (var linha in plano.Linhas)
            {
                texto.AppendLine($"  Linha {linha.Linha.Id} — paredes {string.Join(", ", linha.Linha.Paredes)}");
                texto.AppendLine($"    1ª fiada: {SequenciaDePecas(linha.PrimeiraFiada)}{(linha.PrimeiraFiada.Completa ? "" : "  (INCOMPLETA)")}");
                texto.AppendLine($"    2ª prevista{(linha.LadosDaSegunda.Count > 0 ? $" (defasada {string.Join("", linha.LadosDaSegunda)})" : "")}: {SequenciaDePecas(linha.SegundaFiadaPrevista)}{(linha.SegundaFiadaPrevista.Completa ? "" : "  (INCOMPLETA)")}");
                if (linha.MotivosDeAmarracao.Count > 0)
                    texto.AppendLine($"    amarração: {string.Join("; ", linha.MotivosDeAmarracao)}");
                foreach (var aviso in linha.PrimeiraFiada.Avisos.Concat(linha.SegundaFiadaPrevista.Avisos))
                    texto.AppendLine($"    aviso: {aviso}");
            }

            if (plano.Desvios.Count > 0)
            {
                texto.AppendLine();
                texto.AppendLine("DESVIOS DA REGRA DE QUEM PASSA");
                foreach (var desvio in plano.Desvios)
                    texto.AppendLine($"  {desvio}");
            }

            var avisos = avisosDaLeitura.Concat(plano.Avisos).ToList();
            if (avisos.Count > 0)
            {
                texto.AppendLine();
                texto.AppendLine("AVISOS");
                foreach (var aviso in avisos)
                    texto.AppendLine($"  {aviso}");
            }

            return texto.ToString();
        }

        private static string DescricaoDoEixo(ParedeLida parede)
            => $"{parede.Eixo.Id} ({parede.Parede.WallType.Name}): {parede.Eixo.Inicio} → {parede.Eixo.Fim} | " +
               $"comprimento {parede.Eixo.ComprimentoCm:0.#} | núcleo {parede.Eixo.EspessuraCm:0.#}";

        /// <summary>"Parede 123: Porta 456 | batentes 82,3 → 162,3 (largura 80) | base 0 → topo 210 | corta: 1ª e 2ª fiadas".</summary>
        private static string DescricaoDaAbertura(ParedeLida parede, AberturaNaParede abertura, double alturaDaFiadaCm)
        {
            var fiadasCortadas = new List<string>();
            if (abertura.CortaAFaixa(0, alturaDaFiadaCm)) fiadasCortadas.Add("1ª");
            if (abertura.CortaAFaixa(alturaDaFiadaCm, 2 * alturaDaFiadaCm)) fiadasCortadas.Add("2ª");
            var corta = fiadasCortadas.Count == 0 ? "nenhuma das duas primeiras fiadas" : string.Join(" e ", fiadasCortadas) + " fiada(s)";

            return $"Parede {parede.Eixo.Id}: {abertura.Tipo} {abertura.Id} | batentes {abertura.InicioCm:0.#} → {abertura.FimCm:0.#} " +
                   $"(largura {abertura.LarguraCm:0.#}) | base {abertura.BaseCm:0.#} → topo {abertura.TopoCm:0.#} | corta: {corta}";
        }

        /// <summary>Peças em ordem, agrupando repetições: "34 + 39×7 + 19".</summary>
        private static string SequenciaDePecas(FiadaModulada fiada)
        {
            if (fiada.Pecas.Count == 0)
                return "nenhuma peça";

            var grupos = new List<(int comprimento, int quantidade)>();
            foreach (var peca in fiada.Pecas)
            {
                if (grupos.Count > 0 && grupos[^1].comprimento == peca.Peca.ComprimentoCm)
                    grupos[^1] = (grupos[^1].comprimento, grupos[^1].quantidade + 1);
                else
                    grupos.Add((peca.Peca.ComprimentoCm, 1));
            }

            return string.Join(" + ", grupos.Select(grupo => grupo.quantidade == 1 ? $"{grupo.comprimento}" : $"{grupo.comprimento}×{grupo.quantidade}"));
        }
    }
}
