using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Geometria;
using JFSForge.Core.PrimeiraFiada.Modulacao;
using JFSForge.Core.PrimeiraFiada.Nos;

namespace JFSForge.Core.PrimeiraFiada.Existentes
{
    /// <summary>Bloco já lançado na 1ª fiada, em planta (cm). A origem do bloco é o centro em planta (D12).</summary>
    public sealed class BlocoExistente
    {
        public Vetor2 Centro { get; }

        /// <summary>Direção do comprimento do bloco (vetor Hand da família).</summary>
        public Vetor2 Direcao { get; }

        public double ComprimentoCm { get; }
        public double LarguraCm { get; }

        /// <summary>Identificador do elemento no modelo (no Revit, o ElementId); vazio nos testes.</summary>
        public string Identificador { get; }

        public BlocoExistente(Vetor2 centro, Vetor2 direcao, double comprimentoCm, double larguraCm, string identificador = "")
        {
            Centro = centro;
            Direcao = direcao.Unitario;
            ComprimentoCm = comprimentoCm;
            LarguraCm = larguraCm;
            Identificador = identificador;
        }

        /// <summary>
        /// Agrupa os blocos pela parede dona (geométrica, D6), entre todas as paredes conhecidas. Blocos que nenhuma
        /// parede reconhece ficam de fora.
        /// </summary>
        public static Dictionary<string, List<BlocoExistente>> PorParede(
            IEnumerable<BlocoExistente> blocos, IReadOnlyDictionary<string, EixoDeParede> paredes, Tolerancias tolerancias)
        {
            var porParede = new Dictionary<string, List<BlocoExistente>>();

            foreach (var bloco in blocos)
            {
                var dono = DecisaoPorBlocosExistentes.Dono(bloco, paredes.Keys, paredes, tolerancias);
                if (dono == null)
                    continue;

                if (!porParede.TryGetValue(dono, out var blocosDaParede))
                    porParede[dono] = blocosDaParede = new List<BlocoExistente>();
                blocosDaParede.Add(bloco);
            }

            return porParede;
        }

        /// <summary>Bloco a partir de uma peça planejada (usado nos testes e para simular rodadas seguidas).</summary>
        public static BlocoExistente DaPeca(FiadaModulada fiada, PecaNaLinha peca)
            => new(fiada.CentroEmPlanta(peca), fiada.Linha.Direcao, peca.Peca.ComprimentoCm, fiada.Entrada.Blocos.EspessuraCm);

        /// <summary>Distância de um ponto ao retângulo do bloco em planta (0 se o ponto está dentro).</summary>
        public double DistanciaAte(Vetor2 ponto)
        {
            var relativo = ponto - Centro;
            var aoLongo = Math.Max(Math.Abs(relativo.Ponto(Direcao)) - ComprimentoCm / 2, 0);
            var atravessado = Math.Max(Math.Abs(relativo.Ponto(Direcao.Perpendicular)) - LarguraCm / 2, 0);
            return Math.Sqrt(aoLongo * aoLongo + atravessado * atravessado);
        }

        public override string ToString() => $"{ComprimentoCm}×{LarguraCm} em {Centro} dir {Direcao}";
    }

    /// <summary>
    /// D5: os blocos das vizinhas são restrições. Num encontro entre parede processada e vizinha que já tem blocos,
    /// quem passa já está decidido pelo modelo — a parede processada se adapta.
    /// </summary>
    /// <remarks>
    /// Dono do bloco: a parede paralela a ele (até <see cref="Tolerancias.ParalelismoGraus"/>) cujo eixo passa pelo centro do
    /// bloco (até <see cref="Tolerancias.AgrupamentoDeNosCm"/>); entre paredes colineares, a que contém o centro.
    /// Uma vizinha <b>passa</b> no encontro se um bloco dela cobre o ponto do encontro; se ela tem blocos encostados no
    /// encontro mas nenhum cobre o ponto, ela <b>parou</b> ali e as outras paredes passam.
    /// </remarks>
    public static class DecisaoPorBlocosExistentes
    {
        /// <summary>Folga para dizer que um bloco cobre o ponto do encontro.</summary>
        private const double FolgaParaCobrirOPontoCm = 0.5;

        /// <summary>
        /// Quem passa no encontro segundo os blocos existentes, ou null se nenhuma vizinha do encontro tem blocos nele
        /// (encontro livre: decide a regra / a otimização).
        /// </summary>
        public static IReadOnlySet<string>? QuemPassa(
            No no,
            IReadOnlyDictionary<string, EixoDeParede> paredes,
            IReadOnlyList<BlocoExistente> blocos,
            IReadOnlySet<string> paredesProcessadas,
            Tolerancias tolerancias)
        {
            var paredesDoNo = no.Paredes.Distinct().ToList();
            var vizinhasDoNo = paredesDoNo.Where(paredeId => !paredesProcessadas.Contains(paredeId)).ToList();
            if (vizinhasDoNo.Count == 0)
                return null;

            var maiorEspessura = paredesDoNo.Max(paredeId => paredes[paredeId].EspessuraCm);
            var alcanceDoEncontro = maiorEspessura / 2 + tolerancias.PontaQuaseEncostadaCm;

            var blocosNoEncontro = blocos
                .Where(bloco => bloco.DistanciaAte(no.Posicao) <= alcanceDoEncontro)
                .Select(bloco => (bloco, dono: Dono(bloco, paredesDoNo, paredes, tolerancias)))
                .Where(item => item.dono != null)
                .ToList();

            var vizinhasComBlocos = vizinhasDoNo
                .Where(vizinhaId => blocosNoEncontro.Any(item => item.dono == vizinhaId))
                .ToList();

            if (vizinhasComBlocos.Count == 0)
                return null;

            var vizinhasQuePassam = vizinhasComBlocos
                .Where(vizinhaId => blocosNoEncontro.Any(item => item.dono == vizinhaId
                                                              && item.bloco.DistanciaAte(no.Posicao) <= FolgaParaCobrirOPontoCm))
                .ToHashSet();

            if (vizinhasQuePassam.Count > 0)
                return vizinhasQuePassam;

            // As vizinhas com blocos pararam no encontro: passam as demais paredes dele.
            return paredesDoNo.Where(paredeId => !vizinhasComBlocos.Contains(paredeId)).ToHashSet();
        }

        /// <summary>Parede dona do bloco entre as paredes do encontro, ou null se nenhuma reconhece o bloco.</summary>
        public static string? Dono(BlocoExistente bloco, IEnumerable<string> paredesCandidatas,
                                   IReadOnlyDictionary<string, EixoDeParede> paredes, Tolerancias tolerancias)
        {
            string? melhorDono = null;
            var menorDistanciaForaDaParede = double.MaxValue;

            foreach (var paredeId in paredesCandidatas)
            {
                var parede = paredes[paredeId];

                var angulo = Vetor2.AnguloEntreGraus(bloco.Direcao, parede.Direcao);
                var paralelo = angulo <= tolerancias.ParalelismoGraus || angulo >= 180 - tolerancias.ParalelismoGraus;
                if (!paralelo)
                    continue;

                var distanciaAoEixo = Math.Abs((bloco.Centro - parede.Inicio).Ponto(parede.Direcao.Perpendicular));
                if (distanciaAoEixo > tolerancias.AgrupamentoDeNosCm)
                    continue;

                // Quanto o centro do bloco fica fora do comprimento da parede (0 se dentro).
                var posicaoNaParede = parede.PosicaoDe(bloco.Centro);
                var distanciaForaDaParede = Math.Max(Math.Max(-posicaoNaParede, posicaoNaParede - parede.ComprimentoCm), 0);
                if (distanciaForaDaParede > parede.EspessuraCm + bloco.ComprimentoCm / 2)
                    continue;

                if (distanciaForaDaParede < menorDistanciaForaDaParede)
                {
                    menorDistanciaForaDaParede = distanciaForaDaParede;
                    melhorDono = paredeId;
                }
            }

            return melhorDono;
        }
    }
}
