using JFSForge.Core.PrimeiraFiada.Geometria;

namespace JFSForge.Core.PrimeiraFiada.Nos
{
    /// <summary>Classificação de um nó pelo número de braços e pelos ângulos entre eles (D8).</summary>
    public enum TipoDeNo
    {
        /// <summary>1 braço: a parede termina sem encostar em nada.</summary>
        PontaLivre,

        /// <summary>2 braços opostos: parede dividida em dois trechos colineares (tratar como uma linha só).</summary>
        Continuacao,

        /// <summary>2 braços a 90°.</summary>
        L,

        /// <summary>2 braços em outro ângulo.</summary>
        LObliquo,

        /// <summary>3 braços: dois opostos (cabeça) e um a 90° (pé).</summary>
        T,

        /// <summary>3 braços: dois opostos (cabeça) e um em outro ângulo (pé).</summary>
        TObliquo,

        /// <summary>4 braços: dois pares opostos, a 90° entre si.</summary>
        Cruz,

        /// <summary>4 braços: dois pares opostos, em outro ângulo.</summary>
        CruzObliqua,

        /// <summary>Qualquer outra configuração (ex.: 5 braços, 3 braços sem par oposto). Gera aviso.</summary>
        Irregular
    }

    /// <summary>
    /// Uma parede saindo de um nó. Uma parede que atravessa o nó gera dois braços opostos.
    /// </summary>
    public sealed class Braco
    {
        public string ParedeId { get; }

        /// <summary>Direção unitária saindo do nó, ao longo do eixo da parede.</summary>
        public Vetor2 Direcao { get; }

        /// <summary>True se a parede termina neste nó; false se ela atravessa.</summary>
        public bool ParedeTermina { get; }

        /// <summary>Posição do nó ao longo do eixo da parede (cm a partir do início do eixo).</summary>
        public double PosicaoNaParedeCm { get; }

        public Braco(string paredeId, Vetor2 direcao, bool paredeTermina, double posicaoNaParedeCm)
        {
            ParedeId = paredeId;
            Direcao = direcao.Unitario;
            ParedeTermina = paredeTermina;
            PosicaoNaParedeCm = posicaoNaParedeCm;
        }

        public override string ToString() => $"{ParedeId} {(ParedeTermina ? "termina" : "atravessa")} dir={Direcao}";
    }

    /// <summary>Um ponto de encontro (ou ponta livre) entre eixos de paredes.</summary>
    public sealed class No
    {
        public int Id { get; }
        public Vetor2 Posicao { get; }
        public IReadOnlyList<Braco> Bracos { get; }
        public TipoDeNo Tipo { get; }

        /// <summary>Em T: paredes da cabeça (uma parede contínua, ou duas colineares que terminam no nó). Vazio nos outros tipos.</summary>
        public IReadOnlyList<string> Cabeca { get; }

        /// <summary>Em T: parede do pé. Null nos outros tipos.</summary>
        public string? Pe { get; }

        /// <summary>Em nós de 2 braços: ângulo entre eles (0–180°). Null nos outros tipos.</summary>
        public double? AnguloGraus { get; }

        public No(int id, Vetor2 posicao, IReadOnlyList<Braco> bracos, TipoDeNo tipo,
                  IReadOnlyList<string>? cabeca = null, string? pe = null, double? anguloGraus = null)
        {
            Id = id;
            Posicao = posicao;
            Bracos = bracos;
            Tipo = tipo;
            Cabeca = cabeca ?? Array.Empty<string>();
            Pe = pe;
            AnguloGraus = anguloGraus;
        }

        /// <summary>Paredes distintas que participam do nó.</summary>
        public IEnumerable<string> Paredes => Bracos.Select(braco => braco.ParedeId).Distinct();

        public override string ToString() => $"Nó {Id} {Tipo} em {Posicao} ({Bracos.Count} braços)";
    }

    /// <summary>
    /// Pedaço de uma parede entre dois nós consecutivos ao longo do eixo dela. É a unidade da modulação.
    /// </summary>
    public sealed class TrechoDeParede
    {
        public string ParedeId { get; }

        /// <summary>Início e fim do trecho ao longo do eixo da parede (cm a partir do início do eixo), com InicioCm &lt; FimCm.</summary>
        public double InicioCm { get; }
        public double FimCm { get; }

        public No NoInicio { get; }
        public No NoFim { get; }

        public TrechoDeParede(string paredeId, double inicioCm, double fimCm, No noInicio, No noFim)
        {
            ParedeId = paredeId;
            InicioCm = inicioCm;
            FimCm = fimCm;
            NoInicio = noInicio;
            NoFim = noFim;
        }

        /// <summary>Comprimento eixo a eixo (entre os pontos dos nós).</summary>
        public double ComprimentoCm => FimCm - InicioCm;

        public override string ToString()
            => $"{ParedeId} [{InicioCm:0.#}–{FimCm:0.#}] {NoInicio.Tipo}→{NoFim.Tipo}";
    }
}
