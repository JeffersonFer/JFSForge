using JFSForge.Core.PrimeiraFiada.Configuracao;

namespace JFSForge.Core.PrimeiraFiada.Completar
{
    /// <summary>Tipo de cada fiada da pilha editável (D19).</summary>
    public enum TipoDeFiada { Normal, Bloco11, Custom }

    /// <summary>Uma fiada da pilha composta pelo usuário. AlturaBlocoCm só vale para <see cref="TipoDeFiada.Custom"/>.</summary>
    public sealed record FiadaComposta(TipoDeFiada Tipo, double AlturaBlocoCm);

    public enum TipoDeInterferencia { Laje, Patamar }

    /// <summary>O que fazer onde uma laje/patamar cruza a parede.</summary>
    public enum ModoDeInterferencia { Cortar, Nascer }

    /// <summary>Uma laje ou patamar que cruza a faixa vertical da parede (todas as medidas em cm).</summary>
    public sealed record Interferencia(
        string Id, TipoDeInterferencia Tipo, double EspessuraCm, double BaseCm, double TopoCm,
        bool TrechoParcial, double TrechoCobreCm, double TrechoTotalCm, ModoDeInterferencia Modo);

    public enum EstadoDaPilha { Bate, Falta, Passa }

    /// <summary>A conta da pilha contra a altura da parede.</summary>
    public sealed record Reconciliacao(double TotalCm, double DiffCm, EstadoDaPilha Estado);

    /// <summary>
    /// Uma fiada de preenchimento do vazio deixado por uma interferência "nascer sobre a laje". <see cref="AlturaCm"/> é a
    /// altura da fiada (bloco + junta) fora do trecho; <see cref="AlturaNoTrechoCm"/> é a altura dentro do trecho da laje
    /// (0 = some no trecho, pois a laje ocupa ali).
    /// </summary>
    public sealed record FiadaDePreenchimento(FiadaPlanejada Fiada, double AlturaCm, double AlturaNoTrechoCm);

    /// <summary>O preenchimento do vazio de uma interferência "nascer": as fiadas que entram embaixo da fiada que nasceu.</summary>
    public sealed record Preenchimento(Interferencia Interferencia, IReadOnlyList<FiadaDePreenchimento> Fiadas);

    /// <summary>
    /// A pilha editável de fiadas do "Completar fiadas" (D19): semeia a partir do cálculo, reconcilia contra a altura da
    /// parede e resolve para as fiadas concretas que o <see cref="CopiadorDeFiadas"/> lança (paridade pelo número, especial
    /// por fiada). O recorte de interferências (laje/patamar) é aplicado numa etapa separada, no Revit.
    /// </summary>
    public static class ComposicaoDeFiadas
    {
        /// <summary>Diferença desprezível (arredondamento): abaixo disto, a pilha bate.</summary>
        public const double ToleranciaCm = 0.5;

        /// <summary>Altura total de uma fiada (bloco + junta), em cm.</summary>
        public static double AlturaDaFiadaCm(FiadaComposta fiada, ConfiguracaoPrimeiraFiada configuracao, double juntaCm) => fiada.Tipo switch
        {
            TipoDeFiada.Normal => configuracao.AlturaDaFiadaCm,
            TipoDeFiada.Bloco11 => configuracao.CompletarFiadas.AlturaDoBlocoEspecialCm + juntaCm,
            _ => fiada.AlturaBlocoCm + juntaCm,
        };

        /// <summary>Pilha inicial: as fiadas inteiras do cálculo + a especial da sobra (bloco de 11 ou altura de ajuste), se houver.</summary>
        public static List<FiadaComposta> Semear(CalculoDasFiadas calculo)
        {
            var fiadas = new List<FiadaComposta>(calculo.FiadasInteiras + 1);
            for (var i = 0; i < calculo.FiadasInteiras; i++)
                fiadas.Add(new FiadaComposta(TipoDeFiada.Normal, 0));

            if (calculo.Especial != null)
                fiadas.Add(calculo.Especial.EhBlocoDe11
                    ? new FiadaComposta(TipoDeFiada.Bloco11, 0)
                    : new FiadaComposta(TipoDeFiada.Custom, calculo.Especial.AlturaDoBlocoCm));

            return fiadas;
        }

        public static Reconciliacao Reconciliar(IReadOnlyList<FiadaComposta> fiadas, double alturaDaParedeCm, ConfiguracaoPrimeiraFiada configuracao, double juntaCm)
            => Reconciliar(fiadas, Array.Empty<Interferencia>(), null, alturaDaParedeCm, configuracao, juntaCm);

        /// <summary>
        /// A conta da pilha contra a altura da parede, já com o deslocamento das interferências "nascer sobre a laje" (a
        /// fiada que nasce sobe para o topo da laje + junta e carrega as de cima; o topo da pilha cresce pela folga).
        /// </summary>
        public static Reconciliacao Reconciliar(
            IReadOnlyList<FiadaComposta> fiadas,
            IReadOnlyList<Interferencia> interferencias,
            IReadOnlyDictionary<string, ModoDeInterferencia>? modos,
            double alturaDaParedeCm, ConfiguracaoPrimeiraFiada configuracao, double juntaCm)
        {
            var bases = BasesComInterferencias(fiadas, interferencias, modos, configuracao, juntaCm);
            var total = fiadas.Count == 0 ? 0 : Math.Round(bases[^1] + AlturaDaFiadaCm(fiadas[^1], configuracao, juntaCm), 1);
            var diff = Math.Round(total - alturaDaParedeCm, 1);
            var estado = Math.Abs(diff) <= ToleranciaCm ? EstadoDaPilha.Bate : diff < 0 ? EstadoDaPilha.Falta : EstadoDaPilha.Passa;
            return new Reconciliacao(total, diff, estado);
        }

        /// <summary>
        /// Base de cada fiada (cm), de baixo para cima, com as interferências "nascer sobre a laje" aplicadas: a fiada onde
        /// a laje encosta sobe para <c>topo da laje + junta</c> e todas as de cima sobem junto (a defasagem segue pela paridade
        /// do número). Interferências "cortar" não mexem nas cotas. Modo null usa o modo sugerido de cada interferência.
        /// </summary>
        public static IReadOnlyList<double> BasesComInterferencias(
            IReadOnlyList<FiadaComposta> fiadas,
            IReadOnlyList<Interferencia> interferencias,
            IReadOnlyDictionary<string, ModoDeInterferencia>? modos,
            ConfiguracaoPrimeiraFiada configuracao, double juntaCm)
        {
            // Para cada fiada, o alvo (topo da laje + junta) mais alto de alguma interferência que nasce nela.
            var alvoPorFiada = new Dictionary<int, double>();
            foreach (var interferencia in interferencias)
            {
                if (ModoDe(interferencia, modos) != ModoDeInterferencia.Nascer)
                    continue;

                var indice = FiadaDaInterferencia(fiadas, interferencia, configuracao, juntaCm);
                // A fiada nasce no topo da laje e se alinha a ela como a 1ª fiada à base da parede (o copiador reproduz o
                // deslocamento da 1ª fiada; somar junta aqui empilharia uma junta a mais).
                var alvo = interferencia.TopoCm;
                if (!alvoPorFiada.TryGetValue(indice, out var atual) || alvo > atual)
                    alvoPorFiada[indice] = alvo;
            }

            var bases = new double[fiadas.Count];
            var baseNatural = 0.0;
            var deslocamento = 0.0;
            for (var indice = 0; indice < fiadas.Count; indice++)
            {
                var baseCm = baseNatural + deslocamento;
                if (alvoPorFiada.TryGetValue(indice, out var alvo) && alvo > baseCm)
                {
                    deslocamento += alvo - baseCm;
                    baseCm = alvo;
                }

                bases[indice] = Math.Round(baseCm, 1);
                baseNatural += AlturaDaFiadaCm(fiadas[indice], configuracao, juntaCm);
            }

            return bases;
        }

        /// <summary>
        /// Para cada interferência "nascer sobre a laje", as fiadas que preenchem o vazio deixado embaixo da fiada que nasceu
        /// (a parede inteira subiu para o topo da laje + junta): o vazio vai da base natural dessa fiada até onde ela nasce e
        /// é preenchido como uma mini-parede (fiadas inteiras + ajuste). Fora do trecho, preenche tudo; dentro do trecho, as
        /// fiadas no nível da laje somem e a que a cruza é cortada até a face inferior (a laje ocupa o resto). Vazio para
        /// interferências "cortar".
        /// </summary>
        public static IReadOnlyList<Preenchimento> PlanejarPreenchimentos(
            IReadOnlyList<FiadaComposta> fiadas,
            IReadOnlyList<Interferencia> interferencias,
            IReadOnlyDictionary<string, ModoDeInterferencia>? modos,
            ConfiguracaoPrimeiraFiada configuracao, double juntaCm)
        {
            var preenchimentos = new List<Preenchimento>();
            var contagens = ContagemDePreenchimentos(fiadas, interferencias, modos, configuracao, juntaCm);

            foreach (var interferencia in interferencias)
            {
                if (ModoDe(interferencia, modos) != ModoDeInterferencia.Nascer)
                    continue;

                var indice = FiadaDaInterferencia(fiadas, interferencia, configuracao, juntaCm);
                var baseDoVazio = BaseNaturalDaFiada(fiadas, indice, configuracao, juntaCm);
                var topoDoVazio = interferencia.TopoCm; // onde a fiada nasce: no topo da laje (alinha como a base da parede)
                var alturaDoVazio = Math.Round(topoDoVazio - baseDoVazio, 1);
                if (alturaDoVazio <= ToleranciaCm)
                    continue;

                // Preenchimentos de interferências mais baixas já empurraram a numeração física desta fiada.
                var deslocamentoAbaixo = DeslocamentoDeNumero(contagens, indice, inclusivo: false);

                var composicao = Semear(CalculoDasFiadas.Calcular(alturaDoVazio, configuracao, juntaCm));
                var fiadasDoVazio = new List<FiadaDePreenchimento>(composicao.Count);
                var baseCm = baseDoVazio;
                for (var k = 0; k < composicao.Count; k++)
                {
                    var altura = AlturaDaFiadaCm(composicao[k], configuracao, juntaCm);
                    var numero = indice + 1 + k + deslocamentoAbaixo; // posição física: continua a defasagem a partir da fiada de baixo
                    FiadaEspecial? especial = composicao[k].Tipo switch
                    {
                        TipoDeFiada.Bloco11 => new FiadaEspecial(configuracao.CompletarFiadas.AlturaDoBlocoEspecialCm, EhBlocoDe11: true),
                        TipoDeFiada.Custom => new FiadaEspecial(composicao[k].AlturaBlocoCm, EhBlocoDe11: false),
                        _ => null,
                    };

                    fiadasDoVazio.Add(new FiadaDePreenchimento(
                        new FiadaPlanejada(numero, Math.Round(baseCm, 1), PadraoCopiado: numero % 2 == 1 ? 1 : 2, especial),
                        Math.Round(altura, 1),
                        AlturaNoTrecho(baseCm, altura, interferencia.BaseCm)));
                    baseCm += altura;
                }

                preenchimentos.Add(new Preenchimento(interferencia, fiadasDoVazio));
            }

            return preenchimentos;
        }

        /// <summary>Altura da fiada de preenchimento dentro do trecho da laje: inteira abaixo, cortada na face inferior, ou 0 no nível da laje.</summary>
        private static double AlturaNoTrecho(double baseCm, double alturaCm, double baseDaLajeCm)
        {
            if (baseCm >= baseDaLajeCm - ToleranciaCm) return 0;                                   // no nível da laje (ou acima): some no trecho
            if (baseCm + alturaCm > baseDaLajeCm + ToleranciaCm) return Math.Round(baseDaLajeCm - baseCm, 1); // cruza: corta na face inferior
            return Math.Round(alturaCm, 1);                                                        // abaixo da laje: inteira
        }

        /// <summary>Base natural (sem deslocamento de interferências) da fiada de índice <paramref name="indice"/>.</summary>
        private static double BaseNaturalDaFiada(IReadOnlyList<FiadaComposta> fiadas, int indice, ConfiguracaoPrimeiraFiada configuracao, double juntaCm)
        {
            var baseCm = 0.0;
            for (var i = 0; i < indice && i < fiadas.Count; i++)
                baseCm += AlturaDaFiadaCm(fiadas[i], configuracao, juntaCm);
            return baseCm;
        }

        /// <summary>Índice (0-based) da fiada cujo intervalo natural contém a base da laje — onde a interferência encosta.</summary>
        private static int FiadaDaInterferencia(IReadOnlyList<FiadaComposta> fiadas, Interferencia interferencia, ConfiguracaoPrimeiraFiada configuracao, double juntaCm)
        {
            var baseCm = 0.0;
            for (var indice = 0; indice < fiadas.Count; indice++)
            {
                var topo = baseCm + AlturaDaFiadaCm(fiadas[indice], configuracao, juntaCm);
                if (interferencia.BaseCm < topo - 1e-9)
                    return indice;
                baseCm = topo;
            }

            return Math.Max(0, fiadas.Count - 1);
        }

        private static ModoDeInterferencia ModoDe(Interferencia interferencia, IReadOnlyDictionary<string, ModoDeInterferencia>? modos)
            => modos != null && modos.TryGetValue(interferencia.Id, out var modo) ? modo : interferencia.Modo;

        /// <summary>Por fiada (índice) onde uma interferência "nascer" encosta, quantas fiadas de preenchimento ela insere embaixo da que nasce.</summary>
        private static List<(int indice, int quantidade)> ContagemDePreenchimentos(
            IReadOnlyList<FiadaComposta> fiadas, IReadOnlyList<Interferencia> interferencias,
            IReadOnlyDictionary<string, ModoDeInterferencia>? modos, ConfiguracaoPrimeiraFiada configuracao, double juntaCm)
        {
            var contagens = new List<(int, int)>();
            foreach (var interferencia in interferencias)
            {
                if (ModoDe(interferencia, modos) != ModoDeInterferencia.Nascer)
                    continue;

                var indice = FiadaDaInterferencia(fiadas, interferencia, configuracao, juntaCm);
                var baseDoVazio = BaseNaturalDaFiada(fiadas, indice, configuracao, juntaCm);
                var alturaDoVazio = Math.Round(interferencia.TopoCm - baseDoVazio, 1);
                if (alturaDoVazio <= ToleranciaCm)
                    continue;

                contagens.Add((indice, Semear(CalculoDasFiadas.Calcular(alturaDoVazio, configuracao, juntaCm)).Count));
            }

            return contagens;
        }

        /// <summary>Quantas fiadas de preenchimento foram inseridas abaixo de uma fiada (até o índice, inclusivo ou não) — o quanto a paridade dela avança.</summary>
        private static int DeslocamentoDeNumero(IReadOnlyList<(int indice, int quantidade)> contagens, int ateIndice, bool inclusivo)
            => contagens.Where(c => inclusivo ? c.indice <= ateIndice : c.indice < ateIndice).Sum(c => c.quantidade);

        /// <summary>
        /// Converte a pilha composta nas fiadas concretas para o copiador: a 1ª e a 2ª são puladas por ele (já estão no
        /// modelo); a paridade do número escolhe copiar a 1ª (ímpar) ou a 2ª (par); cada fiada não-normal vira especial.
        /// </summary>
        public static IReadOnlyList<FiadaPlanejada> Resolver(IReadOnlyList<FiadaComposta> fiadas, ConfiguracaoPrimeiraFiada configuracao, double juntaCm)
            => Resolver(fiadas, Array.Empty<Interferencia>(), null, configuracao, juntaCm);

        /// <summary>
        /// Como <see cref="Resolver(IReadOnlyList{FiadaComposta}, ConfiguracaoPrimeiraFiada, double)"/>, mas com as cotas já
        /// deslocadas pelas interferências "nascer sobre a laje" (ver <see cref="BasesComInterferencias"/>). O recorte do
        /// bloco (modo "cortar") não muda cotas e é aplicado depois, no Revit, só no trecho da laje.
        /// </summary>
        public static IReadOnlyList<FiadaPlanejada> Resolver(
            IReadOnlyList<FiadaComposta> fiadas,
            IReadOnlyList<Interferencia> interferencias,
            IReadOnlyDictionary<string, ModoDeInterferencia>? modos,
            ConfiguracaoPrimeiraFiada configuracao, double juntaCm)
        {
            var bases = BasesComInterferencias(fiadas, interferencias, modos, configuracao, juntaCm);
            var contagens = ContagemDePreenchimentos(fiadas, interferencias, modos, configuracao, juntaCm);
            var resultado = new List<FiadaPlanejada>(fiadas.Count);

            for (var indice = 0; indice < fiadas.Count; indice++)
            {
                var numero = indice + 1;
                var fiada = fiadas[indice];
                FiadaEspecial? especial = fiada.Tipo switch
                {
                    TipoDeFiada.Bloco11 => new FiadaEspecial(configuracao.CompletarFiadas.AlturaDoBlocoEspecialCm, EhBlocoDe11: true),
                    TipoDeFiada.Custom => new FiadaEspecial(fiada.AlturaBlocoCm, EhBlocoDe11: false),
                    _ => null,
                };

                // A paridade (copiar a 1ª/2ª) segue a posição física: a fiada que nasce e as de cima contam o preenchimento inserido embaixo.
                var ordinalFisico = numero + DeslocamentoDeNumero(contagens, indice, inclusivo: true);
                resultado.Add(new FiadaPlanejada(numero, bases[indice], PadraoCopiado: ordinalFisico % 2 == 1 ? 1 : 2, especial));
            }

            return resultado;
        }
    }
}
