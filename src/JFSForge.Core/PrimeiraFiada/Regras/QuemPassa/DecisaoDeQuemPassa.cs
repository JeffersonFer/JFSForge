using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Nos;

namespace JFSForge.Core.PrimeiraFiada.Regras.QuemPassa
{
    /// <summary>
    /// Quem passa na 1ª fiada em cada nó, pela regra configurada (D9), quando nenhuma parede do nó tem blocos ainda.
    /// A 2ª fiada inverte (etapa 4). Decisões vindas de blocos existentes e da otimização (D15) entram por cima desta.
    /// </summary>
    public static class DecisaoDeQuemPassa
    {
        /// <summary>Ids das paredes que passam no nó (vazio para ponta livre, continuação e nó irregular).</summary>
        /// <summary>
        /// No T e na cruz, quem passa na 1ª fiada não é convenção: decide o encaixe. A parede que passa leva o 54 centrado
        /// (T: a cabeça com o 54, ou o pé amarrado; cruz: uma direção com o 54 e a outra amarrada) — fica o que fechar
        /// melhor a modulação dos trechos; com vários desses encontros, testa as combinações. A 2ª fiada é sempre o inverso,
        /// então na cruz o 54 aparece nas duas direções, uma em cada fiada.
        /// <see cref="PorRegra"/> continua dando o ponto de partida; o planejador testa a inversão.
        /// </summary>
        public static bool DecidePeloEncaixe(No no) => no.Tipo is TipoDeNo.T or TipoDeNo.TObliquo or TipoDeNo.Cruz or TipoDeNo.CruzObliqua;

        public static IReadOnlySet<string> PorRegra(No no, IReadOnlyDictionary<string, EixoDeParede> paredes, RegrasDeQuemPassa regras)
        {
            switch (no.Tipo)
            {
                case TipoDeNo.L:
                    return SoEsta(EscolherNoL(no, paredes, regras.CantoL, regras.Desempate));

                case TipoDeNo.LObliquo:
                    return SoEsta(EscolherNoObliquo(no.Paredes.ToList(), paredes, regras.Obliquo, regras.Desempate));

                case TipoDeNo.T:
                case TipoDeNo.TObliquo:
                    return regras.T == RegraDoT.Cabeca
                        ? new HashSet<string>(no.Cabeca)
                        : no.Pe != null ? SoEsta(no.Pe) : new HashSet<string>();

                case TipoDeNo.Cruz:
                case TipoDeNo.CruzObliqua:
                    return EscolherNaCruz(no, paredes, regras);

                default:
                    return new HashSet<string>();
            }
        }

        private static IReadOnlySet<string> SoEsta(string paredeId) => new HashSet<string> { paredeId };

        /// <summary>Quão "deitada" a parede está na planta: |cosseno| do ângulo com o eixo X (1 = horizontal, 0 = vertical).</summary>
        private static double Horizontalidade(EixoDeParede parede) => Math.Abs(parede.Direcao.X);

        private static string EscolherNoL(No no, IReadOnlyDictionary<string, EixoDeParede> paredes, RegraDoL regra, Desempate desempate)
        {
            var candidatas = no.Paredes.Select(paredeId => paredes[paredeId]).ToList();

            Func<EixoDeParede, double> pontuacao = regra switch
            {
                RegraDoL.Horizontal => Horizontalidade,
                RegraDoL.Vertical => parede => -Horizontalidade(parede),
                RegraDoL.MaisLonga => parede => parede.ComprimentoCm,
                RegraDoL.MaisCurta => parede => -parede.ComprimentoCm,
                _ => Horizontalidade
            };

            return MaiorPontuacaoComDesempate(candidatas, pontuacao, desempate).Id;
        }

        private static string EscolherNoObliquo(List<string> paredeIds, IReadOnlyDictionary<string, EixoDeParede> paredes, RegraDoObliquo regra, Desempate desempate)
        {
            var candidatas = paredeIds.Select(paredeId => paredes[paredeId]).ToList();

            Func<EixoDeParede, double> pontuacao = regra == RegraDoObliquo.MaisLonga
                ? parede => parede.ComprimentoCm
                : Horizontalidade;

            return MaiorPontuacaoComDesempate(candidatas, pontuacao, desempate).Id;
        }

        private static IReadOnlySet<string> EscolherNaCruz(No no, IReadOnlyDictionary<string, EixoDeParede> paredes, RegrasDeQuemPassa regras)
        {
            // Dois pares de braços opostos; cada par é uma "linha" (uma parede que atravessa ou duas que terminam).
            var semPar = no.Bracos.ToList();
            var pares = new List<HashSet<string>>();

            while (semPar.Count >= 2)
            {
                var braco = semPar[0];
                var maisOposto = semPar.Skip(1).OrderBy(outro => braco.Direcao.Ponto(outro.Direcao)).First();
                pares.Add(new HashSet<string> { braco.ParedeId, maisOposto.ParedeId });
                semPar.Remove(braco);
                semPar.Remove(maisOposto);
            }

            if (pares.Count != 2)
                return new HashSet<string>();

            double HorizontalidadeDoPar(HashSet<string> par) => par.Max(paredeId => Horizontalidade(paredes[paredeId]));
            double ComprimentoDoPar(HashSet<string> par) => par.Sum(paredeId => paredes[paredeId].ComprimentoCm);
            long OrdemDoPar(HashSet<string> par) => par.Min(paredeId => paredes[paredeId].Ordem);

            var primeiroPar = pares[0];
            var segundoPar = pares[1];
            double pontuacaoDoPrimeiro, pontuacaoDoSegundo;

            var usarComprimento = regras.Cruz == RegraDaCruz.MaisLonga
                || (no.Tipo == TipoDeNo.CruzObliqua && regras.Obliquo == RegraDoObliquo.MaisLonga);

            if (usarComprimento)
            {
                pontuacaoDoPrimeiro = ComprimentoDoPar(primeiroPar);
                pontuacaoDoSegundo = ComprimentoDoPar(segundoPar);
            }
            else if (regras.Cruz == RegraDaCruz.Vertical && no.Tipo == TipoDeNo.Cruz)
            {
                pontuacaoDoPrimeiro = -HorizontalidadeDoPar(primeiroPar);
                pontuacaoDoSegundo = -HorizontalidadeDoPar(segundoPar);
            }
            else
            {
                pontuacaoDoPrimeiro = HorizontalidadeDoPar(primeiroPar);
                pontuacaoDoSegundo = HorizontalidadeDoPar(segundoPar);
            }

            if (Math.Abs(pontuacaoDoPrimeiro - pontuacaoDoSegundo) > 1e-6)
                return pontuacaoDoPrimeiro > pontuacaoDoSegundo ? primeiroPar : segundoPar;

            var parMaisAntigo = OrdemDoPar(primeiroPar) <= OrdemDoPar(segundoPar) ? primeiroPar : segundoPar;
            var parMaisNovo = ReferenceEquals(parMaisAntigo, primeiroPar) ? segundoPar : primeiroPar;
            return regras.Desempate == Desempate.MaisAntiga ? parMaisAntigo : parMaisNovo;
        }

        private static EixoDeParede MaiorPontuacaoComDesempate(List<EixoDeParede> candidatas, Func<EixoDeParede, double> pontuacao, Desempate desempate)
        {
            var maiorPontuacao = candidatas.Max(pontuacao);
            var empatadas = candidatas.Where(parede => Math.Abs(pontuacao(parede) - maiorPontuacao) <= 1e-6).ToList();

            return desempate == Desempate.MaisAntiga
                ? empatadas.OrderBy(parede => parede.Ordem).First()
                : empatadas.OrderByDescending(parede => parede.Ordem).First();
        }
    }
}
