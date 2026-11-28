using JFSForge.Core.PrimeiraFiada.Aberturas;
using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Core.PrimeiraFiada.Regras
{
    /// <summary>
    /// Perguntas sobre a posição de uma peça dentro do candidato, usadas pelas regras. Fica num lugar só para que todas
    /// as regras entendam "quina", "meio", "ao lado do 54" etc. da mesma forma.
    /// </summary>
    public static class PosicaoNoTrecho
    {
        private static bool EhPrimeira(Candidato candidato, int indice) => indice == 0;

        private static bool EhUltima(Candidato candidato, int indice) => indice == candidato.Pecas.Count - 1;

        /// <summary>Quina (ponta que passa no canto), ponta livre ou trecho comum.</summary>
        public static LugarDaPeca Lugar(Candidato candidato, int indice)
        {
            var segmento = candidato.Segmento;

            if ((EhPrimeira(candidato, indice) && segmento.PontaInicio == TipoDePonta.Canto)
                || (EhUltima(candidato, indice) && segmento.PontaFim == TipoDePonta.Canto))
                return LugarDaPeca.NaQuina;

            if ((EhPrimeira(candidato, indice) && segmento.PontaInicio == TipoDePonta.Livre)
                || (EhUltima(candidato, indice) && segmento.PontaFim == TipoDePonta.Livre))
                return LugarDaPeca.NaPontaLivre;

            if (!segmento.TemVaos)
                return LugarDaPeca.NoTrecho;

            if (VaoQueContem(candidato, indice) is { PuxaCompensadores: true })
                return LugarDaPeca.NoVao;

            if (Batentes(candidato).Any(batente => batente.Encontro == EncontroComOBatente.Faceando && batente.IndiceDaPeca == indice))
                return LugarDaPeca.NoBatente;

            return LugarDaPeca.NoTrecho;
        }

        /// <summary>No meio da parede: entre blocos inteiros (fora dos grupos de peças especiais das pontas).</summary>
        public static bool NoMeioDaParede(Candidato candidato, int indice) => candidato.EstaNoMiolo(indice);

        /// <summary>Na ponta que para num L, perpendicular ao bloco que entra no nó (amarração do L).</summary>
        public static bool NaAmarracaoDoL(Candidato candidato, int indice)
            => (EhPrimeira(candidato, indice) && candidato.Segmento.PontaEhAmarracaoDeL(doInicio: true))
            || (EhUltima(candidato, indice) && candidato.Segmento.PontaEhAmarracaoDeL(doInicio: false));

        /// <summary>
        /// Encostada numa quina de L: logo depois da peça da quina (parede que passa) ou na amarração do L (parede que para).
        /// </summary>
        public static bool EncostadaNaQuina(Candidato candidato, int indice)
        {
            var segmento = candidato.Segmento;
            var quantidade = candidato.Pecas.Count;

            var depoisDaQuinaDoInicio = segmento.PontaInicio == TipoDePonta.Canto && quantidade > 1 && indice == 1;
            var antesDaQuinaDoFim = segmento.PontaFim == TipoDePonta.Canto && quantidade > 1 && indice == quantidade - 2;

            return depoisDaQuinaDoInicio || antesDaQuinaDoFim || NaAmarracaoDoL(candidato, indice);
        }

        /// <summary>
        /// Quantos 54 encostam na peça, em linha (0, 1 ou 2): o 54 fixo do T/cruz na ponta do trecho e os 54 vizinhos
        /// dentro do próprio trecho.
        /// </summary>
        public static int QuantidadeDe54AoLado(Candidato candidato, int indice)
        {
            var pecas = candidato.Pecas;
            var segmento = candidato.Segmento;
            var quantidade = 0;

            if (EhPrimeira(candidato, indice) && segmento.PontaInicio == TipoDePonta.PecaFixa) quantidade++;
            if (EhUltima(candidato, indice) && segmento.PontaFim == TipoDePonta.PecaFixa) quantidade++;
            if (indice > 0 && pecas[indice - 1].Cumpre(PapelPeca.T)) quantidade++;
            if (indice < pecas.Count - 1 && pecas[indice + 1].Cumpre(PapelPeca.T)) quantidade++;

            return quantidade;
        }

        // ─── Aberturas (D17) ──────────────────────────────────────────────────────────────────────────────────────
        // Faceando é exato: a peça de fora termina no batente (o bloco de dentro do vão começa a uma junta dele). Diferença
        // menor que ToleranciaNoBatenteCm é só arredondamento de medida.

        /// <summary>Folga de medida ao comparar uma face de bloco com o batente (arredondamentos do desenho).</summary>
        public const double ToleranciaNoBatenteCm = 0.1;

        /// <summary>O vão que contém a peça inteira (ela some no recorte quando o vão corta a fiada); null se nenhum.</summary>
        public static VaoNoSegmento? VaoQueContem(Candidato candidato, int indice)
        {
            var peca = candidato.Posicionadas()[indice];
            var junta = candidato.Segmento.Linha.JuntaCm;
            return candidato.Segmento.Vaos.FirstOrDefault(vao => peca.InicioCm >= vao.InicioCm - junta && peca.FimCm <= vao.FimCm + junta);
        }

        /// <summary>
        /// Cada batente de vão dentro do segmento, visto do lado de fora: a peça encostada nele, se ela faceia ou atravessa,
        /// e quanto sobra depois do recorte. Batentes fora do segmento (vão passando da ponta) não entram.
        /// </summary>
        public static IReadOnlyList<BatenteNoTrecho> Batentes(Candidato candidato)
            => candidato.BatentesMedidos ??= MedirBatentes(candidato);

        /// <summary>A peça some no recorte: está inteira dentro de um vão que corta esta fiada (as regras de vizinhança não valem).</summary>
        public static bool SomeNoRecorte(Candidato candidato, int indice)
            => candidato.Segmento.TemVaos && VaoQueContem(candidato, indice) is { CortaAFiada: true };

        /// <summary>
        /// A peça está no espaço entre a ponta do trecho e um batente colado no nó (menor que meio bloco + junta): ali valem
        /// compensadores e combinações deles (portas a 5, 10 ou 15 cm do nó são comuns).
        /// </summary>
        public static bool NaZonaPertoDoNo(Candidato candidato, int indice)
        {
            if (!candidato.Segmento.TemVaos)
                return false;

            var peca = candidato.Posicionadas()[indice];
            var junta = candidato.Segmento.Linha.JuntaCm;

            return Batentes(candidato).Any(batente => batente.Encontro == EncontroComOBatente.VaoPertoDoNo
                && (batente.LadoDoInicioDoVao ? peca.FimCm <= batente.PosicaoCm + junta : peca.InicioCm >= batente.PosicaoCm - junta));
        }

        private static IReadOnlyList<BatenteNoTrecho> MedirBatentes(Candidato candidato)
        {
            var segmento = candidato.Segmento;
            if (!segmento.TemVaos)
                return Array.Empty<BatenteNoTrecho>();

            var comprimento = segmento.ComprimentoCm;
            var junta = segmento.Linha.JuntaCm;
            var meioBloco = segmento.Linha.Principal(PapelPeca.Meio)?.ComprimentoCm ?? 0;
            var posicionadas = candidato.Posicionadas();
            var batentes = new List<BatenteNoTrecho>();

            foreach (var vao in segmento.Vaos)
            {
                // Batente do início do vão: o lado de fora vai para o início do segmento.
                if (vao.InicioCm > junta)
                    batentes.Add(MedirBatente(vao, ladoDoInicioDoVao: true, vao.InicioCm, zonaDeFora: vao.InicioCm,
                                              posicionadas.Select((peca, indice) => (indice, inicio: peca.InicioCm, fim: peca.FimCm)),
                                              junta, meioBloco));

                // Batente do fim do vão: espelhado, o lado de fora vai para o fim do segmento.
                if (vao.FimCm < comprimento - junta)
                    batentes.Add(MedirBatente(vao, ladoDoInicioDoVao: false, vao.FimCm, zonaDeFora: comprimento - vao.FimCm,
                                              posicionadas.Select((peca, indice) => (indice, inicio: comprimento - peca.FimCm, fim: comprimento - peca.InicioCm)),
                                              junta, meioBloco));
            }

            return batentes;
        }

        /// <summary>
        /// Mede um batente numa coordenada em que o lado de fora é [0, zonaDeFora] e o batente fica em zonaDeFora.
        /// </summary>
        private static BatenteNoTrecho MedirBatente(VaoNoSegmento vao, bool ladoDoInicioDoVao, double posicaoNoSegmento, double zonaDeFora,
                                                    IEnumerable<(int indice, double inicio, double fim)> pecasVistasDeFora,
                                                    double junta, double meioBloco)
        {
            if (zonaDeFora < meioBloco + junta)
                return new BatenteNoTrecho(vao, ladoDoInicioDoVao, posicaoNoSegmento, zonaDeFora, EncontroComOBatente.VaoPertoDoNo, null, 0);

            var pecas = pecasVistasDeFora.ToList();

            // Atravessando: começa do lado de fora e termina dentro do vão; o recorte deixa a sobra de fora.
            var atravessando = pecas.FirstOrDefault(peca => peca.inicio < zonaDeFora - ToleranciaNoBatenteCm && peca.fim > zonaDeFora + ToleranciaNoBatenteCm);
            if (atravessando != default)
                return new BatenteNoTrecho(vao, ladoDoInicioDoVao, posicaoNoSegmento, zonaDeFora, EncontroComOBatente.Atravessando,
                                           atravessando.indice, zonaDeFora - atravessando.inicio);

            // A última peça de fora: termina no batente (faceando) ou antes dele (afastada, com junta no batente).
            var ultimaDeFora = pecas.Where(peca => peca.fim <= zonaDeFora + ToleranciaNoBatenteCm)
                                    .OrderByDescending(peca => peca.fim)
                                    .FirstOrDefault();
            if (ultimaDeFora == default)
                return new BatenteNoTrecho(vao, ladoDoInicioDoVao, posicaoNoSegmento, zonaDeFora, EncontroComOBatente.Afastado, null, zonaDeFora);

            var distancia = zonaDeFora - ultimaDeFora.fim;
            return distancia <= ToleranciaNoBatenteCm
                ? new BatenteNoTrecho(vao, ladoDoInicioDoVao, posicaoNoSegmento, zonaDeFora, EncontroComOBatente.Faceando,
                                      ultimaDeFora.indice, ultimaDeFora.fim - ultimaDeFora.inicio)
                : new BatenteNoTrecho(vao, ladoDoInicioDoVao, posicaoNoSegmento, zonaDeFora, EncontroComOBatente.Afastado,
                                      ultimaDeFora.indice, distancia);
        }

        /// <summary>Na ponta que para encostada, perpendicular, no 54 de um T ou de uma cruz.</summary>
        public static bool EncostadaPerpendicularNo54(Candidato candidato, int indice)
            => (EhPrimeira(candidato, indice) && candidato.Segmento.PontaEncostaNo54(doInicio: true))
            || (EhUltima(candidato, indice) && candidato.Segmento.PontaEncostaNo54(doInicio: false));
    }
}
