using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Core.PrimeiraFiada.Aberturas
{
    /// <summary>
    /// Como as peças de um trecho encontram os batentes dos vãos (D17) — um lugar só para a geometria do batente: a
    /// tolerância de medida, a zona mínima de fora e a classificação faceando / atravessando / afastado / perto do nó.
    /// Quem julga se o batente está dentro da regra é <see cref="Regras.Preferencias.PecaNoBatente"/>.
    /// </summary>
    public static class MedicaoDeBatentes
    {
        /// <summary>Folga de medida ao comparar uma face de bloco com o batente (arredondamentos do desenho).</summary>
        public const double ToleranciaCm = 0.1;

        /// <summary>
        /// Menor espaço do lado de fora (da ponta do trecho até o batente) para o batente seguir a regra: meio bloco + junta.
        /// Abaixo disso é vão colado no nó, onde valem compensadores.
        /// </summary>
        public static double ZonaMinimaDeForaCm(LinhaDeBlocos linha)
            => (linha.Principal(PapelPeca.Meio)?.ComprimentoCm ?? 0) + linha.JuntaCm;

        /// <summary>Um batente de vão dentro de um trecho: posição (cm no trecho), lado e espaço do lado de fora.</summary>
        public readonly record struct BatenteDoVao(double PosicaoCm, bool LadoDoInicioDoVao, double ZonaDeForaCm);

        /// <summary>Os batentes do vão que caem dentro do trecho (o lado de fora precisa ter mais que uma junta).</summary>
        public static IEnumerable<BatenteDoVao> BatentesDentroDoTrecho(VaoNoSegmento vao, double comprimentoDoTrecho, double junta)
        {
            if (vao.InicioCm > junta)
                yield return new BatenteDoVao(vao.InicioCm, LadoDoInicioDoVao: true, ZonaDeForaCm: vao.InicioCm);

            if (vao.FimCm < comprimentoDoTrecho - junta)
                yield return new BatenteDoVao(vao.FimCm, LadoDoInicioDoVao: false, ZonaDeForaCm: comprimentoDoTrecho - vao.FimCm);
        }

        /// <summary>Resultado da medida: como a peça encontra o batente, qual peça (índice) e a sobra de fora (ou a distância, se afastada).</summary>
        public readonly record struct Medida(EncontroComOBatente Encontro, int? IndiceDaPeca, double SobraForaCm);

        /// <summary>
        /// Mede um batente. <paramref name="pecas"/>: início e fim de cada peça, em cm no trecho, na ordem do trecho.
        /// </summary>
        public static Medida Medir(IReadOnlyList<(double inicio, double fim)> pecas, BatenteDoVao batente, double comprimentoDoTrecho, LinhaDeBlocos linha)
        {
            var zonaDeFora = batente.ZonaDeForaCm;
            if (zonaDeFora < ZonaMinimaDeForaCm(linha))
                return new Medida(EncontroComOBatente.VaoPertoDoNo, null, 0);

            // Na coordenada "vista de fora", o lado de fora é [0, zonaDeFora] e o batente fica em zonaDeFora.
            var vistasDeFora = pecas
                .Select((peca, indice) => batente.LadoDoInicioDoVao
                    ? (indice, inicio: peca.inicio, fim: peca.fim)
                    : (indice, inicio: comprimentoDoTrecho - peca.fim, fim: comprimentoDoTrecho - peca.inicio))
                .ToList();

            // Atravessando: começa do lado de fora e termina dentro do vão; o recorte deixa a sobra de fora.
            var atravessando = vistasDeFora.FirstOrDefault(peca => peca.inicio < zonaDeFora - ToleranciaCm && peca.fim > zonaDeFora + ToleranciaCm);
            if (atravessando != default)
                return new Medida(EncontroComOBatente.Atravessando, atravessando.indice, zonaDeFora - atravessando.inicio);

            // A última peça de fora: termina no batente (faceando) ou antes dele (afastada, com espaço até o batente).
            var ultimaDeFora = vistasDeFora.Where(peca => peca.fim <= zonaDeFora + ToleranciaCm).OrderByDescending(peca => peca.fim).FirstOrDefault();
            if (ultimaDeFora == default)
                return new Medida(EncontroComOBatente.Afastado, null, zonaDeFora);

            var distancia = zonaDeFora - ultimaDeFora.fim;
            return distancia <= ToleranciaCm
                ? new Medida(EncontroComOBatente.Faceando, ultimaDeFora.indice, ultimaDeFora.fim - ultimaDeFora.inicio)
                : new Medida(EncontroComOBatente.Afastado, ultimaDeFora.indice, distancia);
        }

        /// <summary>Todos os batentes de um candidato, medidos pelo lado de fora.</summary>
        public static IReadOnlyList<BatenteNoTrecho> DoCandidato(Candidato candidato)
        {
            var segmento = candidato.Segmento;
            if (!segmento.TemVaos)
                return Array.Empty<BatenteNoTrecho>();

            var pecas = candidato.Posicionadas().Select(peca => (peca.InicioCm, peca.FimCm)).ToList();
            var batentes = new List<BatenteNoTrecho>();

            foreach (var vao in segmento.Vaos)
            foreach (var batente in BatentesDentroDoTrecho(vao, segmento.ComprimentoCm, segmento.Linha.JuntaCm))
            {
                var medida = Medir(pecas, batente, segmento.ComprimentoCm, segmento.Linha);
                batentes.Add(new BatenteNoTrecho(vao, batente.LadoDoInicioDoVao, batente.PosicaoCm, batente.ZonaDeForaCm,
                                                 medida.Encontro, medida.IndiceDaPeca, medida.SobraForaCm));
            }

            return batentes;
        }
    }
}
