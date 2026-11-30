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
        /// Juntas variáveis por igual (trecho fora do módulo, D16): quanto cada junta tem a mais (positivo) ou a menos
        /// (negativo) que a nominal. Zero nos candidatos com juntas explícitas (<see cref="ComJuntas"/>).
        /// </summary>
        public double AcrescimoPorJuntaCm { get; }

        /// <summary>Quanto a junta da ponta do início (encostada num encontro ou num 54) tem a mais que a nominal.</summary>
        public double AcrescimoNaPontaDoInicioCm { get; }

        /// <summary>Quanto a junta da ponta do fim (encostada num encontro ou num 54) tem a mais que a nominal.</summary>
        public double AcrescimoNaPontaDoFimCm { get; }

        /// <summary>Largura real de cada junta entre peças (Pecas.Count − 1 valores), na ordem.</summary>
        public IReadOnlyList<double> LarguraDasJuntas { get; }

        /// <summary>Juntas variáveis por igual (D16): todas as juntas entre peças e as das pontas marcadas.</summary>
        public Candidato(SegmentoDeModulacao segmento, IReadOnlyList<PecaDaLinha> pecas,
                         double folgaInicioCm = 0, double folgaFimCm = 0, double acrescimoPorJuntaCm = 0,
                         bool juntaDoInicioVaria = false, bool juntaDoFimVaria = false)
            : this(segmento, pecas, folgaInicioCm, folgaFimCm,
                   Enumerable.Repeat(segmento.Linha.JuntaCm + acrescimoPorJuntaCm, Math.Max(pecas.Count - 1, 0)).ToList(),
                   juntaDoInicioVaria ? acrescimoPorJuntaCm : 0, juntaDoFimVaria ? acrescimoPorJuntaCm : 0)
        {
            AcrescimoPorJuntaCm = acrescimoPorJuntaCm;
        }

        private Candidato(SegmentoDeModulacao segmento, IReadOnlyList<PecaDaLinha> pecas, double folgaInicioCm, double folgaFimCm,
                          IReadOnlyList<double> larguraDasJuntas, double acrescimoNaPontaDoInicioCm, double acrescimoNaPontaDoFimCm)
        {
            Segmento = segmento;
            FolgaInicioCm = folgaInicioCm;
            FolgaFimCm = folgaFimCm;
            AcrescimoNaPontaDoInicioCm = acrescimoNaPontaDoInicioCm;
            (Pecas, LarguraDasJuntas, AcrescimoNaPontaDoFimCm) = Fundir(segmento.Linha, pecas, larguraDasJuntas, acrescimoNaPontaDoFimCm, out var foiFundido);
            FoiFundido = foiFundido;
        }

        /// <summary>
        /// D25: pares que a linha manda fundir (linha 14 × 39: 34 ao lado de 4) viram uma peça só (39), em qualquer ordem.
        /// A peça nova começa onde a primeira começava; se a junta entre as duas não era a nominal, a diferença vai para a
        /// junta seguinte (ou a anterior, ou a ponta do fim), e nenhuma outra peça sai do lugar.
        /// </summary>
        private static (IReadOnlyList<PecaDaLinha> pecas, IReadOnlyList<double> juntas, double acrescimoNaPontaDoFim) Fundir(
            LinhaDeBlocos linha, IReadOnlyList<PecaDaLinha> pecas, IReadOnlyList<double> larguraDasJuntas, double acrescimoNaPontaDoFim, out bool foiFundido)
        {
            // As listas só são copiadas na primeira fusão: a maioria dos candidatos não tem par para fundir.
            List<PecaDaLinha>? novasPecas = null;
            List<double>? novasJuntas = null;
            var atuais = pecas;

            for (var indice = 0; linha.Fusoes.Count > 0 && indice + 1 < atuais.Count; indice++)
            {
                var resultado = linha.PecaFundida(atuais[indice].ComprimentoCm, atuais[indice + 1].ComprimentoCm);
                if (resultado == null)
                    continue;

                novasPecas ??= pecas.ToList();
                novasJuntas ??= larguraDasJuntas.ToList();
                atuais = novasPecas;

                var diferenca = novasJuntas[indice] - linha.JuntaCm;
                novasPecas[indice] = resultado;
                novasPecas.RemoveAt(indice + 1);
                novasJuntas.RemoveAt(indice);

                if (Math.Abs(diferenca) > 1e-9)
                {
                    if (indice < novasJuntas.Count)
                        novasJuntas[indice] += diferenca;
                    else if (indice > 0)
                        novasJuntas[indice - 1] += diferenca;
                    else
                        acrescimoNaPontaDoFim += diferenca;
                }

                indice--; // a peça nova pode fundir de novo com a seguinte
            }

            foiFundido = novasPecas != null;
            return (novasPecas ?? pecas, novasJuntas ?? larguraDasJuntas, acrescimoNaPontaDoFim);
        }

        /// <summary>
        /// Candidato com a largura de cada junta dada (aberturas, D17): o ajuste fica onde precisa — na junta ao lado da peça
        /// do batente, ou dentro do vão, onde some no recorte.
        /// </summary>
        public static Candidato ComJuntas(SegmentoDeModulacao segmento, IReadOnlyList<PecaDaLinha> pecas, IReadOnlyList<double> larguraDasJuntas,
                                          double acrescimoNaPontaDoInicioCm = 0, double acrescimoNaPontaDoFimCm = 0)
        {
            if (larguraDasJuntas.Count != Math.Max(pecas.Count - 1, 0))
                throw new ArgumentException("Uma largura por junta entre peças.", nameof(larguraDasJuntas));

            return new Candidato(segmento, pecas, 0, 0, larguraDasJuntas, acrescimoNaPontaDoInicioCm, acrescimoNaPontaDoFimCm);
        }

        /// <summary>Teve um par fundido (D25): pode ter ficado igual a outro candidato.</summary>
        public bool FoiFundido { get; }

        /// <summary>Texto que identifica o candidato (peças, juntas, folgas e pontas): dois candidatos com a mesma assinatura são iguais.</summary>
        public string Assinatura()
            => ChaveDasPecas(Pecas) + "|" +
               string.Join(",", LarguraDasJuntas.Select(Medida)) + "|" +
               string.Join(",", new[] { FolgaInicioCm, FolgaFimCm, AcrescimoNaPontaDoInicioCm, AcrescimoNaPontaDoFimCm }.Select(Medida));

        /// <summary>Comprimentos das peças em texto, na ordem (ex.: "39,39,19").</summary>
        public static string ChaveDasPecas(IEnumerable<PecaDaLinha> pecas) => string.Join(",", pecas.Select(peca => peca.ComprimentoCm));

        private static string Medida(double valor) => valor.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

        public int Quantidade => Pecas.Count;

        public double FolgaTotalCm => FolgaInicioCm + FolgaFimCm;

        // ─── Juntas ──────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Uma junta do candidato: onde começa (cm a partir do início do segmento) e a largura real.</summary>
        public readonly record struct JuntaReal(double InicioCm, double LarguraCm)
        {
            public double FimCm => InicioCm + LarguraCm;
        }

        private IReadOnlyList<JuntaReal>? juntasVariaveisCalculadas;

        /// <summary>
        /// Juntas diferentes da nominal que ficam à vista (entre peças e nas pontas). Juntas dentro de um vão que corta a
        /// fiada não contam: somem no recorte (D17).
        /// </summary>
        public IReadOnlyList<JuntaReal> JuntasVariaveis() => juntasVariaveisCalculadas ??= CalcularJuntasVariaveis();

        private IReadOnlyList<JuntaReal> CalcularJuntasVariaveis()
        {
            var nominal = Segmento.Linha.JuntaCm;
            var todas = new List<JuntaReal>();
            var posicionadas = Posicionadas();

            if (posicionadas.Count > 0 && Math.Abs(AcrescimoNaPontaDoInicioCm) > 1e-9)
                todas.Add(new JuntaReal(posicionadas[0].InicioCm - nominal - AcrescimoNaPontaDoInicioCm, nominal + AcrescimoNaPontaDoInicioCm));

            for (var indice = 0; indice < LarguraDasJuntas.Count; indice++)
                if (Math.Abs(LarguraDasJuntas[indice] - nominal) > 1e-9)
                    todas.Add(new JuntaReal(posicionadas[indice].FimCm, LarguraDasJuntas[indice]));

            if (posicionadas.Count > 0 && Math.Abs(AcrescimoNaPontaDoFimCm) > 1e-9)
                todas.Add(new JuntaReal(posicionadas[^1].FimCm, nominal + AcrescimoNaPontaDoFimCm));

            return todas.Where(junta => !SomeNoRecorte(junta, nominal)).ToList();
        }

        private bool SomeNoRecorte(JuntaReal junta, double nominal)
            => Segmento.Vaos.Any(vao => vao.SomeNoRecorte(junta.InicioCm, junta.FimCm, nominal));

        /// <summary>Há juntas à vista diferentes da nominal (trecho pintado no Revit).</summary>
        public bool TemJuntasVariaveis => JuntasVariaveis().Count > 0;

        public int QuantidadeDeJuntasVariaveis => JuntasVariaveis().Count;

        /// <summary>A junta à vista mais afastada da nominal (a nominal se nenhuma varia).</summary>
        public double JuntaRealCm
            => JuntasVariaveis().Select(junta => junta.LarguraCm).DefaultIfEmpty(Segmento.Linha.JuntaCm)
                .OrderByDescending(largura => Math.Abs(largura - Segmento.Linha.JuntaCm)).First();

        /// <summary>"3 junta(s) de 1,2 cm" ou "2 junta(s) de 0,5 a 2 cm".</summary>
        public string DescricaoDasJuntasVariaveis()
        {
            var larguras = JuntasVariaveis().Select(junta => junta.LarguraCm).ToList();
            if (larguras.Count == 0)
                return "nenhuma junta variável";

            var menor = larguras.Min();
            var maior = larguras.Max();
            var medida = maior - menor < 0.005 ? $"{menor:0.##}" : $"{menor:0.##} a {maior:0.##}";
            return $"{larguras.Count} junta(s) de {medida} cm";
        }

        private IReadOnlyList<PecaPosicionada>? posicionadasCalculadas;

        /// <summary>Batentes já medidos por <see cref="Regras.PosicaoNoTrecho.Batentes"/> (medidos uma vez por candidato).</summary>
        internal IReadOnlyList<Aberturas.BatenteNoTrecho>? BatentesMedidos { get; set; }

        /// <summary>Peças com as posições calculadas (largura de cada junta + acréscimo da ponta). Calculadas uma vez só.</summary>
        public IReadOnlyList<PecaPosicionada> Posicionadas() => posicionadasCalculadas ??= CalcularPosicoes();

        private IReadOnlyList<PecaPosicionada> CalcularPosicoes()
        {
            var posicionadas = new List<PecaPosicionada>(Pecas.Count);
            var inicioDaProximaPeca = FolgaInicioCm + AcrescimoNaPontaDoInicioCm;

            for (var indice = 0; indice < Pecas.Count; indice++)
            {
                posicionadas.Add(new PecaPosicionada(Pecas[indice], inicioDaProximaPeca));
                inicioDaProximaPeca += Pecas[indice].ComprimentoCm + (indice < LarguraDasJuntas.Count ? LarguraDasJuntas[indice] : 0);
            }

            return posicionadas;
        }

        /// <summary>Comprimento ocupado: peças + juntas entre elas + acréscimo nas juntas das pontas + folgas.</summary>
        public double ComprimentoOcupadoCm
            => Pecas.Count == 0
                ? FolgaTotalCm
                : Pecas.Sum(peca => peca.ComprimentoCm) + LarguraDasJuntas.Sum() + AcrescimoNaPontaDoInicioCm + AcrescimoNaPontaDoFimCm + FolgaTotalCm;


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
            else if (AcrescimoPorJuntaCm == 0 && TemJuntasVariaveis) texto += $" ({DescricaoDasJuntasVariaveis()})";

            return texto;
        }

        public override string ToString() => Resumo();
    }
}
