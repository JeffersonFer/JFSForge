using JFSForge.Core.PrimeiraFiada.Geometria;

namespace JFSForge.Core.Agrupador
{
    /// <summary>
    /// Referencial de uma parede (cm): início e direção do eixo em planta e cota da base. u = ao longo (a partir do início),
    /// v = à esquerda da direção, w = acima da base.
    /// </summary>
    public sealed record ReferencialDaParede(Vetor2 Inicio, Vetor2 Direcao, double BaseCm)
    {
        public Vetor2 Normal => Direcao.Unitario.Perpendicular;

        public (double U, double V, double W) ParaLocal(Vetor2 ponto, double zCm)
        {
            var d = ponto - Inicio;
            return (d.Ponto(Direcao.Unitario), d.Ponto(Normal), zCm - BaseCm);
        }

        public (Vetor2 Ponto, double ZCm) ParaMundo(double u, double v, double w) =>
            (Inicio + Direcao.Unitario * u + Normal * v, BaseCm + w);
    }

    /// <summary>
    /// Leva elementos da mestra para um membro (G5/G8). No referencial de cada parede:
    /// u' = u (mesmo sentido) ou comprimento − u (invertido); v' = ±v; w' = w.
    /// O sinal de v sai do par sentido/espelho: inverter o sentido sem espelho é um giro de 180° (v troca de lado);
    /// espelhar troca de lado de novo. Espelhada = a transformação inverte a orientação (determinante negativo): o
    /// elemento replicado precisa ser espelhado também (famílias assimétricas).
    /// </summary>
    public sealed class TransformacaoDeMembro
    {
        private readonly ReferencialDaParede _mestra;
        private readonly ReferencialDaParede _membro;
        private readonly double _comprimentoCm;
        private readonly double _sinalDeV;

        public Sentido Sentido { get; }
        public bool Espelhada { get; }

        public TransformacaoDeMembro(ReferencialDaParede mestra, ReferencialDaParede membro, double comprimentoCm, Sentido sentido, bool espelhada)
        {
            _mestra = mestra;
            _membro = membro;
            _comprimentoCm = comprimentoCm;
            Sentido = sentido;
            Espelhada = espelhada;
            _sinalDeV = (sentido == Sentido.Invertido) != espelhada ? -1 : 1;
        }

        /// <summary>Posição ao longo da mestra → posição ao longo do membro.</summary>
        public double PosicaoAoLongo(double uCm) => Sentido == Sentido.Invertido ? _comprimentoCm - uCm : uCm;

        public (Vetor2 Ponto, double ZCm) Ponto(Vetor2 ponto, double zCm)
        {
            var (u, v, w) = _mestra.ParaLocal(ponto, zCm);
            return _membro.ParaMundo(PosicaoAoLongo(u), _sinalDeV * v, w);
        }

        /// <summary>Direção em planta (ex.: orientação de um bloco) levada da mestra para o membro.</summary>
        public Vetor2 Direcao(Vetor2 direcao)
        {
            var du = direcao.Ponto(_mestra.Direcao.Unitario);
            var dv = direcao.Ponto(_mestra.Normal);
            var duNoMembro = Sentido == Sentido.Invertido ? -du : du;
            return _membro.Direcao.Unitario * duNoMembro + _membro.Normal * (_sinalDeV * dv);
        }
    }
}
