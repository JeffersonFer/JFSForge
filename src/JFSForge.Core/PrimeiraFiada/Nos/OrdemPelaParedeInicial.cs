using JFSForge.Core.PrimeiraFiada.Configuracao;

namespace JFSForge.Core.PrimeiraFiada.Nos
{
    /// <summary>
    /// Ordem das paredes a partir de uma parede inicial (D21): a inicial, depois as que encostam nela, depois as que
    /// encostam nessas, e assim por diante (busca em largura pelos encontros). Cada parede de uma mesma parede é visitada
    /// na ordem dos encontros ao longo dela. Grupo de paredes que não encosta no anterior continua pela parede mais perto
    /// das já ordenadas.
    /// </summary>
    public static class OrdemPelaParedeInicial
    {
        public static List<string> Calcular(IReadOnlyList<EixoDeParede> paredes, string paredeInicialId, Tolerancias tolerancias)
        {
            if (paredes.All(parede => parede.Id != paredeInicialId))
                throw new ArgumentException($"A parede inicial {paredeInicialId} não está entre as paredes.", nameof(paredeInicialId));

            var grafo = MontadorDeGrafo.Montar(paredes, tolerancias);
            var porId = paredes.ToDictionary(parede => parede.Id);
            var ordem = new List<string>();
            var visitadas = new HashSet<string>();
            var fila = new Queue<string>();

            void Enfileirar(string paredeId)
            {
                if (visitadas.Add(paredeId))
                    fila.Enqueue(paredeId);
            }

            Enfileirar(paredeInicialId);
            while (ordem.Count < paredes.Count)
            {
                if (fila.Count == 0)
                    Enfileirar(MaisPertoDasOrdenadas(paredes, porId, visitadas, ordem));

                var atual = fila.Dequeue();
                ordem.Add(atual);

                var encontrosAoLongoDaParede = grafo.NosDaParede(atual)
                    .OrderBy(no => no.Bracos.First(braco => braco.ParedeId == atual).PosicaoNaParedeCm);
                foreach (var no in encontrosAoLongoDaParede)
                    foreach (var outra in no.Paredes.Where(paredeId => paredeId != atual && porId.ContainsKey(paredeId)))
                        Enfileirar(outra);
            }

            return ordem;
        }

        private static string MaisPertoDasOrdenadas(IReadOnlyList<EixoDeParede> paredes, Dictionary<string, EixoDeParede> porId,
                                                    HashSet<string> visitadas, List<string> ordem)
            => paredes
                .Where(parede => !visitadas.Contains(parede.Id))
                .OrderBy(parede => ordem.Min(ordenada => Distancia(parede, porId[ordenada])))
                .ThenBy(parede => parede.Id, StringComparer.Ordinal)
                .First().Id;

        /// <summary>Menor distância entre as pontas dos dois eixos (basta para escolher o próximo grupo).</summary>
        private static double Distancia(EixoDeParede uma, EixoDeParede outra)
            => new[] { uma.Inicio, uma.Fim }.SelectMany(ponta => new[] { ponta.DistanciaAte(outra.Inicio), ponta.DistanciaAte(outra.Fim) }).Min();
    }
}
