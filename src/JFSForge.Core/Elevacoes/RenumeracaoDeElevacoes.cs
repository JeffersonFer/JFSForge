namespace JFSForge.Core.Elevacoes
{
    /// <summary>Uma elevação a renumerar: onde está o marcador (planta) e se olha para uma parede horizontal (ao longo de X).</summary>
    public sealed record ElevacaoARenumerar(long Id, string Prefixo, double X, double Y, double Z, bool Horizontal);

    /// <summary>
    /// Regra de numeração das elevações (a do Renumerador): cada prefixo conta do 1. Dentro do prefixo, primeiro as
    /// elevações de paredes horizontais, de cima para baixo (Y decrescente) e da esquerda para a direita (X); depois as
    /// de paredes verticais, da esquerda para a direita (X) e de baixo para cima (Y). As coordenadas são arredondadas
    /// (o mesmo arredondamento do Renumerador) para paredes quase alinhadas caírem na mesma fileira; empate final pela
    /// altura (Z, pavimento de baixo primeiro).
    /// </summary>
    public static class RenumeracaoDeElevacoes
    {
        /// <param name="casas">Casas decimais do arredondamento das coordenadas (nas unidades delas).</param>
        public static List<(long Id, string Nome)> Numerar(IEnumerable<ElevacaoARenumerar> elevacoes, int casas = 1)
        {
            var nomes = new List<(long Id, string Nome)>();

            foreach (var grupo in elevacoes.GroupBy(elevacao => elevacao.Prefixo).OrderBy(grupo => grupo.Key, StringComparer.Ordinal))
            {
                double R(double valor) => Math.Round(valor, casas);

                var horizontais = grupo.Where(elevacao => elevacao.Horizontal)
                    .OrderByDescending(elevacao => R(elevacao.Y)).ThenBy(elevacao => R(elevacao.X)).ThenBy(elevacao => elevacao.Z);
                var verticais = grupo.Where(elevacao => !elevacao.Horizontal)
                    .OrderBy(elevacao => R(elevacao.X)).ThenBy(elevacao => R(elevacao.Y)).ThenBy(elevacao => elevacao.Z);

                var numero = 1;
                foreach (var elevacao in horizontais.Concat(verticais))
                    nomes.Add((elevacao.Id, $"{grupo.Key}{numero++}"));
            }

            return nomes;
        }
    }
}
