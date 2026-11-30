namespace JFSForge.Core.PrimeiraFiada.Modulacao
{
    /// <summary>Uma fiada cuja modulação ainda pode variar: os trechos e os melhores candidatos de cada um.</summary>
    public sealed record FiadaEmEscolha(SegmentosDaFiada Segmentos, IReadOnlyList<ResultadoDaModulacao> Resultados);

    /// <summary>
    /// Escolhe, para cada trecho de uma ou mais fiadas, um entre os melhores candidatos, minimizando o custo total que
    /// quem chama calcula (normalmente: custo das fiadas + amarração entre elas). Busca simples: troca um trecho de cada
    /// vez e mantém a troca se o total cair; repete algumas passadas.
    /// </summary>
    /// <remarks>
    /// Usada pela previsão: a 1ª varia e a 2ª sai dela, defasada (D18). Aceita mais de uma fiada, para quando houver
    /// fiadas que variem juntas.
    /// </remarks>
    public static class EscolhaConjuntaDeCandidatos
    {
        /// <param name="fiadas">Fiadas que variam, na ordem em que são percorridas.</param>
        /// <param name="avaliar">Recebe as fiadas montadas (mesma ordem) e devolve o resultado e o custo total.</param>
        /// <param name="passadas">Quantas vezes percorrer todos os trechos (para antes se uma passada não melhorar nada).</param>
        public static TResultado Escolher<TResultado>(
            IReadOnlyList<FiadaEmEscolha> fiadas,
            Func<IReadOnlyList<FiadaModulada>, (TResultado resultado, double custo)> avaliar,
            int passadas)
        {
            // Escolha de cada trecho: índice em Melhores (0 = o melhor do trecho sozinho); -1 = trecho sem modulação.
            var escolhas = fiadas
                .Select(fiada => fiada.Resultados.Select(resultado => resultado.Melhores.Count > 0 ? 0 : -1).ToArray())
                .ToList();

            (TResultado resultado, double custo) Montar()
            {
                var montadas = fiadas.Select((fiada, indiceDaFiada) =>
                {
                    var escolhidos = fiada.Resultados
                        .Select((resultado, indice) => escolhas[indiceDaFiada][indice] >= 0 ? resultado.Melhores[escolhas[indiceDaFiada][indice]] : null)
                        .ToList();
                    return ModuladorDeLinha.Montar(fiada.Segmentos, fiada.Resultados, escolhidos);
                }).ToList();

                return avaliar(montadas);
            }

            var melhor = Montar();

            for (var passada = 0; passada < passadas; passada++)
            {
                var melhorou = false;

                for (var indiceDaFiada = 0; indiceDaFiada < fiadas.Count; indiceDaFiada++)
                {
                    var resultados = fiadas[indiceDaFiada].Resultados;
                    var escolha = escolhas[indiceDaFiada];

                    for (var indiceDoSegmento = 0; indiceDoSegmento < resultados.Count; indiceDoSegmento++)
                    {
                        var opcoes = resultados[indiceDoSegmento].Melhores.Count;
                        if (opcoes <= 1)
                            continue;

                        var escolhaAtual = escolha[indiceDoSegmento];

                        for (var opcao = 0; opcao < opcoes; opcao++)
                        {
                            if (opcao == escolhaAtual)
                                continue;

                            escolha[indiceDoSegmento] = opcao;
                            var tentativa = Montar();

                            if (tentativa.custo < melhor.custo - 1e-9)
                            {
                                melhor = tentativa;
                                escolhaAtual = opcao;
                                melhorou = true;
                            }
                        }

                        escolha[indiceDoSegmento] = escolhaAtual;
                    }
                }

                if (!melhorou)
                    break;
            }

            return melhor.resultado;
        }
    }
}
