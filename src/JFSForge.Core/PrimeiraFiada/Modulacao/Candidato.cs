using JFSForge.Core.PrimeiraFiada.Linhas;

namespace JFSForge.Core.PrimeiraFiada.Modulacao
{
    /// <summary>Uma peça posicionada no segmento.</summary>
    public sealed class PecaPosicionada
    {
        public PecaDaLinha Peca { get; }

        /// <summary>Início da peça, em cm a partir do início do segmento.</summary>
        public double InicioCm { get; }

        public double FimCm => InicioCm + Peca.ComprimentoCm;

        public PecaPosicionada(PecaDaLinha peca, double inicioCm)
        {
            Peca = peca;
            InicioCm = inicioCm;
        }

        public override string ToString() => $"{Peca.ComprimentoCm}@{InicioCm:0.##}";
    }

    /// <summary>
    /// Uma forma de preencher o segmento: a sequência de peças, do início para o fim, e como a sobra foi tratada.
    /// </summary>
    public sealed class Candidato
    {
        public SegmentoDeModulacao Segmento { get; }

        /// <summary>Peças do início para o fim.</summary>
        public IReadOnlyList<PecaDaLinha> Pecas { get; }

        /// <summary>Espaço vazio antes da primeira peça (só em ponta livre).</summary>
        public double FolgaInicioCm { get; }

        /// <summary>Espaço vazio depois da última peça (só em ponta livre).</summary>
        public double FolgaFimCm { get; }

        /// <summary>
        /// Quanto cada junta tem a mais (positivo) ou a menos (negativo) que a junta nominal: juntas variáveis, usadas quando
        /// o trecho está fora do módulo. Vale para as juntas entre peças e para as juntas das pontas marcadas abaixo.
        /// </summary>
        public double AcrescimoPorJuntaCm { get; }

        /// <summary>A junta da ponta do início (encostada num encontro ou num 54) também varia.</summary>
        public bool JuntaDoInicioVaria { get; }

        /// <summary>A junta da ponta do fim (encostada num encontro ou num 54) também varia.</summary>
        public bool JuntaDoFimVaria { get; }

        public Candidato(SegmentoDeModulacao segmento, IReadOnlyList<PecaDaLinha> pecas,
                         double folgaInicioCm = 0, double folgaFimCm = 0, double acrescimoPorJuntaCm = 0,
                         bool juntaDoInicioVaria = false, bool juntaDoFimVaria = false)
        {
            Segmento = segmento;
            Pecas = pecas;
            FolgaInicioCm = folgaInicioCm;
            FolgaFimCm = folgaFimCm;
            AcrescimoPorJuntaCm = acrescimoPorJuntaCm;
            JuntaDoInicioVaria = juntaDoInicioVaria;
            JuntaDoFimVaria = juntaDoFimVaria;
        }

        public int Quantidade => Pecas.Count;

        public double FolgaTotalCm => FolgaInicioCm + FolgaFimCm;

        /// <summary>As juntas foram alteradas para fechar o trecho (fora do módulo).</summary>
        public bool TemJuntasVariaveis => Math.Abs(AcrescimoPorJuntaCm) > 1e-9;

        /// <summary>Espessura real de cada junta variável (nominal + acréscimo).</summary>
        public double JuntaRealCm => Segmento.Linha.JuntaCm + AcrescimoPorJuntaCm;

        /// <summary>Quantas juntas variam: entre peças, mais as das pontas marcadas.</summary>
        public int QuantidadeDeJuntasVariaveis
            => !TemJuntasVariaveis ? 0 : Math.Max(Pecas.Count - 1, 0) + (JuntaDoInicioVaria ? 1 : 0) + (JuntaDoFimVaria ? 1 : 0);

        private double AcrescimoNaPontaDoInicio => JuntaDoInicioVaria ? AcrescimoPorJuntaCm : 0;

        private double AcrescimoNaPontaDoFim => JuntaDoFimVaria ? AcrescimoPorJuntaCm : 0;

        private IReadOnlyList<PecaPosicionada>? posicionadasCalculadas;

        /// <summary>Batentes já medidos por <see cref="Regras.PosicaoNoTrecho.Batentes"/> (medidos uma vez por candidato).</summary>
        internal IReadOnlyList<Aberturas.BatenteNoTrecho>? BatentesMedidos { get; set; }

        /// <summary>Peças com as posições calculadas (junta nominal + acréscimo). Calculadas uma vez só.</summary>
        public IReadOnlyList<PecaPosicionada> Posicionadas() => posicionadasCalculadas ??= CalcularPosicoes();

        private IReadOnlyList<PecaPosicionada> CalcularPosicoes()
        {
            var posicionadas = new List<PecaPosicionada>(Pecas.Count);
            var inicioDaProximaPeca = FolgaInicioCm + AcrescimoNaPontaDoInicio;
            var juntaEfetiva = Segmento.Linha.JuntaCm + AcrescimoPorJuntaCm;

            foreach (var peca in Pecas)
            {
                posicionadas.Add(new PecaPosicionada(peca, inicioDaProximaPeca));
                inicioDaProximaPeca += peca.ComprimentoCm + juntaEfetiva;
            }

            return posicionadas;
        }

        /// <summary>Comprimento ocupado: peças + juntas entre elas + acréscimo nas juntas das pontas + folgas.</summary>
        public double ComprimentoOcupadoCm
        {
            get
            {
                if (Pecas.Count == 0)
                    return FolgaTotalCm;

                var comprimentoDasJuntas = (Pecas.Count - 1) * (Segmento.Linha.JuntaCm + AcrescimoPorJuntaCm);
                return Pecas.Sum(peca => peca.ComprimentoCm) + comprimentoDasJuntas + AcrescimoNaPontaDoInicio + AcrescimoNaPontaDoFim + FolgaTotalCm;
            }
        }

        /// <summary>Quantas peças especiais (não inteiras) estão no começo e no fim, em sequência contínua a partir da ponta.</summary>
        public (int noInicio, int noFim) GruposDePonta()
        {
            var noInicio = Pecas.TakeWhile(peca => !peca.Cumpre(PapelPeca.Inteiro)).Count();

            if (noInicio == Pecas.Count)
                return (noInicio, 0);

            var noFim = Pecas.Reverse().TakeWhile(peca => !peca.Cumpre(PapelPeca.Inteiro)).Count();
            return (noInicio, noFim);
        }

        /// <summary>True se a peça no índice está fora dos grupos de ponta (no miolo, entre inteiros).</summary>
        public bool EstaNoMiolo(int indiceDaPeca)
        {
            var (noInicio, noFim) = GruposDePonta();
            return indiceDaPeca >= noInicio && indiceDaPeca < Pecas.Count - noFim;
        }

        /// <summary>Texto curto: ex. "34 + 39×7 (folga fim 2)".</summary>
        public string Resumo()
        {
            var partes = new List<string>();
            var indice = 0;

            while (indice < Pecas.Count)
            {
                var comprimento = Pecas[indice].ComprimentoCm;
                var repeticoes = 1;
                while (indice + repeticoes < Pecas.Count && Pecas[indice + repeticoes].ComprimentoCm == comprimento)
                    repeticoes++;

                partes.Add(repeticoes > 1 ? $"{comprimento}×{repeticoes}" : $"{comprimento}");
                indice += repeticoes;
            }

            var texto = partes.Count == 0 ? "(vazio)" : string.Join(" + ", partes);

            if (FolgaInicioCm > 0) texto += $" (folga início {FolgaInicioCm:0.#})";
            if (FolgaFimCm > 0) texto += $" (folga fim {FolgaFimCm:0.#})";
            if (AcrescimoPorJuntaCm > 0) texto += $" (+{AcrescimoPorJuntaCm:0.##} por junta)";

            return texto;
        }

        public override string ToString() => Resumo();
    }
}
