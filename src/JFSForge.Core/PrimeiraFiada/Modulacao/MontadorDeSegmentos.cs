using JFSForge.Core.PrimeiraFiada.Aberturas;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Nos;

namespace JFSForge.Core.PrimeiraFiada.Modulacao
{
    /// <summary>Segmento a preencher, posicionado na coordenada da linha de modulação.</summary>
    public sealed class SegmentoPosicionado
    {
        public SegmentoDeModulacao Segmento { get; }
        public double InicioNaLinhaCm { get; }

        public SegmentoPosicionado(SegmentoDeModulacao segmento, double inicioNaLinhaCm)
        {
            Segmento = segmento;
            InicioNaLinhaCm = inicioNaLinhaCm;
        }

        public double FimNaLinhaCm => InicioNaLinhaCm + Segmento.ComprimentoCm;

        public override string ToString() => $"[{InicioNaLinhaCm:0.#}–{FimNaLinhaCm:0.#}] {Segmento.PontaInicio}→{Segmento.PontaFim}";
    }

    /// <summary>Peça colocada pelo montador (ex.: peça de T centrada no pé), antes do preenchimento.</summary>
    public sealed class PecaFixaPosicionada
    {
        public PecaDaLinha Peca { get; }
        public double InicioNaLinhaCm { get; }
        public No No { get; }

        public PecaFixaPosicionada(PecaDaLinha peca, double inicioNaLinhaCm, No no)
        {
            Peca = peca;
            InicioNaLinhaCm = inicioNaLinhaCm;
            No = no;
        }

        public double FimNaLinhaCm => InicioNaLinhaCm + Peca.ComprimentoCm;
    }

    /// <summary>O que precisa ser preenchido numa fiada de uma linha de modulação.</summary>
    public sealed class SegmentosDaFiada
    {
        public LinhaDeModulacao Linha { get; }
        public LinhaDeBlocos Blocos { get; }
        public IReadOnlyList<SegmentoPosicionado> Segmentos { get; }
        public IReadOnlyList<PecaFixaPosicionada> Fixas { get; }
        public IReadOnlyList<string> Avisos { get; }

        public SegmentosDaFiada(LinhaDeModulacao linha, LinhaDeBlocos blocos, IReadOnlyList<SegmentoPosicionado> segmentos,
                                IReadOnlyList<PecaFixaPosicionada> fixas, IReadOnlyList<string> avisos)
        {
            Linha = linha;
            Blocos = blocos;
            Segmentos = segmentos;
            Fixas = fixas;
            Avisos = avisos;
        }
    }

    /// <summary>
    /// Converte uma linha de modulação + a decisão de quem passa em cada nó nos segmentos de uma fiada
    /// (geometria do zíper dos encontros, regra 2 da peça de T).
    /// </summary>
    /// <remarks>
    /// Pontas da linha:
    /// - ponta livre → <see cref="TipoDePonta.Livre"/> no próprio nó;
    /// - a parede passa → vai até a face externa da outra (+ meia espessura) e leva peça de canto (<see cref="TipoDePonta.Canto"/>);
    /// - a parede para → termina na face da outra menos a junta (<see cref="TipoDePonta.Encontro"/>);
    /// - encontro oblíquo → sempre para na face (distância corrigida pelo ângulo), com aviso: amarração oblíqua não é modulada.
    /// Nós internos (a linha atravessa):
    /// - continuação → nada;
    /// - T em que a cabeça passa → peça de T fixa, centrada no pé (se a linha tiver peça de T);
    /// - cruz em que a linha passa → nada;
    /// - a outra parede passa → a linha é cortada na largura dela + uma junta de cada lado.
    /// </remarks>
    public static class MontadorDeSegmentos
    {
        /// <summary>Corte (a outra parede atravessa) ou peça fixa (peça de T), em ordem ao longo da linha.</summary>
        private sealed class EventoNaLinha
        {
            public double Inicio;
            public double Fim;

            /// <summary>Null para corte; preenchido para peça fixa.</summary>
            public PecaDaLinha? PecaFixa;

            public No? No;

            /// <summary>Peça fixa: quanto ela pode sair do centro do nó e ainda cobrir a outra parede inteira.</summary>
            public double FolgaParaDeslocar;
        }

        /// <summary>Trecho mais curto que isto é modulado na montagem para saber se fecha (os longos sempre fecham).</summary>
        private const double ComprimentoParaConferirSeFechaCm = 80;

        /// <summary>Passo da busca do deslocamento da peça de T.</summary>
        private const double PassoDoDeslocamentoCm = 0.5;

        public static SegmentosDaFiada Montar(
            LinhaDeModulacao linha,
            LinhaDeBlocos blocos,
            IReadOnlyDictionary<string, EixoDeParede> paredes,
            Func<No, IReadOnlySet<string>> quemPassa,
            ConfiguracaoPrimeiraFiada configuracao,
            string descricao,
            int numeroDaFiada = 1,
            CacheDeModulacao? cache = null)
        {
            var tolerancias = configuracao.Tolerancias;
            var baseDaFiada = (numeroDaFiada - 1) * configuracao.AlturaDaFiadaCm;
            var topoDaFiada = baseDaFiada + configuracao.AlturaDaFiadaCm;
            var avisos = new List<string>();
            // Aberturas desligadas na configuração: os trechos ficam sem vãos (lançamento de parede sem aberturas).
            var aberturasDaLinha = configuracao.Aberturas.ConsiderarNaModulacao
                ? AberturasDaLinha.Posicionar(linha, paredes)
                : Array.Empty<AberturasDaLinha.AberturaNaLinha>();
            var junta = blocos.JuntaCm;

            // Encontro "reto": ângulo entre as paredes a até a tolerância de 90°, ou seja, |seno| ≥ cos(tolerância).
            var senoMinimoParaSerReto = Math.Cos(tolerancias.ParalelismoGraus * Math.PI / 180.0);

            // Pontas da linha.
            var (posicaoDoInicio, pontaDoInicio) = Ponta(linha.NoInicial, linha.Partes[0].ParedeId, ehOInicio: true, linha, paredes, quemPassa, junta, senoMinimoParaSerReto, avisos);
            var (posicaoDoFim, pontaDoFim) = Ponta(linha.NoFinal, linha.Partes[^1].ParedeId, ehOInicio: false, linha, paredes, quemPassa, junta, senoMinimoParaSerReto, avisos);

            // Eventos internos: cortes e peças fixas.
            var eventos = new List<EventoNaLinha>();
            var indiceDaParte = 0;

            foreach (var (no, posicaoNaLinha) in linha.NosInternos())
            {
                var paredesDaLinhaNoNo = new HashSet<string> { linha.Partes[indiceDaParte].ParedeId, linha.Partes[indiceDaParte + 1].ParedeId };
                indiceDaParte++;

                if (no.Tipo == TipoDeNo.Continuacao)
                    continue;

                var bracosDasOutras = no.Bracos.Where(braco => !paredesDaLinhaNoNo.Contains(braco.ParedeId)).ToList();
                if (bracosDasOutras.Count == 0)
                    continue;

                var espessuraDaOutra = bracosDasOutras.Max(braco => paredes[braco.ParedeId].EspessuraCm);
                var senoDoAngulo = Math.Abs(linha.Direcao.Vetorial(bracosDasOutras[0].Direcao));
                var encontroReto = senoDoAngulo >= senoMinimoParaSerReto;
                var linhaPassa = quemPassa(no).Overlaps(paredesDaLinhaNoNo);

                if (!encontroReto)
                    avisos.Add($"{descricao}: encontro oblíquo em {no.Posicao} ({no.Tipo}); amarração oblíqua não é modulada.");

                if (linhaPassa)
                {
                    var pecaDeT = blocos.Principal(PapelPeca.T);

                    // T e cruz: a parede que passa leva a peça de T (54) centrada no encontro.
                    if ((no.Tipo is TipoDeNo.T or TipoDeNo.Cruz) && encontroReto && pecaDeT != null)
                    {
                        var metadeDaPeca = pecaDeT.ComprimentoCm / 2.0;
                        eventos.Add(new EventoNaLinha
                        {
                            Inicio = posicaoNaLinha - metadeDaPeca, Fim = posicaoNaLinha + metadeDaPeca, PecaFixa = pecaDeT, No = no,
                            FolgaParaDeslocar = Math.Max(0, (pecaDeT.ComprimentoCm - espessuraDaOutra) / 2.0),
                        });
                    }
                }
                else
                {
                    var metadeDoCorte = (espessuraDaOutra / 2.0 + junta) / (encontroReto ? 1.0 : Math.Max(senoDoAngulo, 0.1));
                    eventos.Add(new EventoNaLinha { Inicio = posicaoNaLinha - metadeDoCorte, Fim = posicaoNaLinha + metadeDoCorte, No = no });
                }
            }

            eventos = eventos.OrderBy(evento => evento.Inicio).ToList();

            // Montagem dos segmentos, da esquerda para a direita.
            var segmentos = new List<SegmentoPosicionado>();
            var fixas = new List<PecaFixaPosicionada>();
            var inicioDoSegmentoAtual = posicaoDoInicio;
            var pontaDoSegmentoAtual = pontaDoInicio;
            TipoDeNo? noDoSegmentoAtual = linha.NoInicial.Tipo;
            var numeroDaParte = 1;

            SegmentoDeModulacao NovoSegmento(double inicio, double fim, TipoDePonta pontaDoInicioDele, TipoDePonta pontaDoFimDele,
                                             TipoDeNo? noDoInicioDele, TipoDeNo? noDoFimDele, int parte)
            {
                var vaos = AberturasDaLinha.NoSegmento(aberturasDaLinha, inicio, fim, baseDaFiada, topoDaFiada, configuracao.Aberturas.CompensadoresSobJanelas);
                return new SegmentoDeModulacao(blocos, fim - inicio, pontaDoInicioDele, pontaDoFimDele, $"{descricao}, parte {parte}",
                                               noDoInicioDele, noDoFimDele, vaos, numeroDaFiada);
            }

            void FecharSegmento(double fimDoSegmento, TipoDePonta pontaDoFimDoSegmento, TipoDeNo? noDoFimDoSegmento)
            {
                var comprimento = fimDoSegmento - inicioDoSegmentoAtual;

                if (comprimento < -tolerancias.FechamentoCm)
                {
                    avisos.Add($"{descricao}: segmento com comprimento negativo ({comprimento:0.#} cm) em {inicioDoSegmentoAtual:0.#}; ignorado.");
                    return;
                }

                if (comprimento > tolerancias.FechamentoCm)
                {
                    var segmento = NovoSegmento(inicioDoSegmentoAtual, fimDoSegmento, pontaDoSegmentoAtual, pontaDoFimDoSegmento,
                                                noDoSegmentoAtual, noDoFimDoSegmento, numeroDaParte);
                    segmentos.Add(new SegmentoPosicionado(segmento, inicioDoSegmentoAtual));
                    numeroDaParte++;
                }
            }

            // Um trecho fecha se é vazio, longo, ou se a modulação encontra solução para ele (não fica sem peças). Com
            // "comJuntaNormal", a solução também não pode ter junta variável.
            bool Fecha(double inicio, double fim, TipoDePonta pontaDoInicioDele, TipoDePonta pontaDoFimDele,
                       TipoDeNo? noDoInicioDele, TipoDeNo? noDoFimDele, int parte, bool comJuntaNormal = false)
            {
                var comprimento = fim - inicio;
                if (comprimento < -tolerancias.FechamentoCm)
                    return false;
                if (comprimento <= tolerancias.FechamentoCm || comprimento >= ComprimentoParaConferirSeFechaCm)
                    return true;

                var segmento = NovoSegmento(inicio, fim, pontaDoInicioDele, pontaDoFimDele, noDoInicioDele, noDoFimDele, parte);
                var resultado = cache != null ? cache.Modular(segmento) : AvaliadorDeModulacao.Modular(segmento, configuracao);
                return resultado.Escolhido != null && !(comJuntaNormal && resultado.Escolhido.Candidato.TemJuntasVariaveis);
            }

            // Peça de T (regra do usuário, PAR17): se o trecho de um lado ficaria vazio, o 54 sai do centro do T para o
            // outro lado o mínimo que faz os dois trechos fecharem, até o limite da linha (e sem descobrir a outra parede).
            double DeslocamentoDaPecaDeT(int indice)
            {
                var evento = eventos[indice];
                var limite = Math.Min(blocos.Limites.DeslocamentoMaximoDaPecaDeTCm, evento.FolgaParaDeslocar);
                if (limite <= 0)
                    return 0;

                var (fimDoDepois, pontaDoDepois, noDoDepois) = indice + 1 < eventos.Count
                    ? eventos[indice + 1].PecaFixa == null
                        ? (eventos[indice + 1].Inicio, TipoDePonta.Encontro, eventos[indice + 1].No?.Tipo)
                        : (eventos[indice + 1].Inicio - junta, TipoDePonta.PecaFixa, eventos[indice + 1].No?.Tipo)
                    : (posicaoDoFim, pontaDoFim, linha.NoFinal.Tipo);

                bool AntesFecha(double deslocamento, bool comJuntaNormal = false) => Fecha(inicioDoSegmentoAtual, evento.Inicio + deslocamento - junta, pontaDoSegmentoAtual,
                                                              TipoDePonta.PecaFixa, noDoSegmentoAtual, evento.No?.Tipo, numeroDaParte, comJuntaNormal);
                bool DepoisFecha(double deslocamento, bool comJuntaNormal = false) => Fecha(evento.Fim + deslocamento + junta, fimDoDepois, TipoDePonta.PecaFixa,
                                                               pontaDoDepois, evento.No?.Tipo, noDoDepois, numeroDaParte + 1, comJuntaNormal);

                // Só o trecho que ficaria vazio (tem comprimento, mas nenhuma peça cabe). O 54 que não cabe entre os
                // encontros (trecho negativo) continua sem peça de T, com aviso, como antes.
                if (evento.Inicio - junta < inicioDoSegmentoAtual - tolerancias.FechamentoCm
                    || evento.Fim + junta > fimDoDepois + tolerancias.FechamentoCm)
                    return 0;

                var antesFecha = AntesFecha(0);
                var depoisFecha = DepoisFecha(0);
                if (antesFecha && depoisFecha)
                    return 0;

                // Para longe do trecho que ficaria vazio; se os dois ficariam, tenta os dois sentidos. Primeiro o menor
                // deslocamento que fecha com junta normal (o trecho que ficaria vazio não ganha junta variável); se nenhum,
                // o menor que fecha.
                var sentidos = !antesFecha && !depoisFecha ? new[] { +1, -1 } : !antesFecha ? new[] { +1 } : new[] { -1 };
                foreach (var comJuntaNormal in new[] { true, false })
                {
                    for (var passo = PassoDoDeslocamentoCm; passo <= limite + 1e-9; passo += PassoDoDeslocamentoCm)
                    {
                        foreach (var sentido in sentidos)
                        {
                            var deslocamento = sentido * passo;
                            if (AntesFecha(deslocamento, comJuntaNormal && !antesFecha) && DepoisFecha(deslocamento, comJuntaNormal && !depoisFecha))
                                return deslocamento;
                        }
                    }
                }

                return 0;
            }

            for (var indice = 0; indice < eventos.Count; indice++)
            {
                var evento = eventos[indice];
                var inicioDoProximoEvento = indice + 1 < eventos.Count ? eventos[indice + 1].Inicio : posicaoDoFim;

                if (evento.PecaFixa == null)
                {
                    FecharSegmento(evento.Inicio, TipoDePonta.Encontro, evento.No?.Tipo);
                    inicioDoSegmentoAtual = evento.Fim;
                    pontaDoSegmentoAtual = TipoDePonta.Encontro;
                    noDoSegmentoAtual = evento.No?.Tipo;
                    continue;
                }

                var deslocamentoDoT = DeslocamentoDaPecaDeT(indice);
                if (deslocamentoDoT != 0)
                {
                    evento.Inicio += deslocamentoDoT;
                    evento.Fim += deslocamentoDoT;
                    avisos.Add($"{descricao}: a peça de T em {evento.No!.Posicao} saiu {Math.Abs(deslocamentoDoT):0.#} cm do centro do T para o trecho vizinho não ficar vazio.");
                }

                var cabe = evento.Inicio - junta >= inicioDoSegmentoAtual - tolerancias.FechamentoCm
                        && evento.Fim + junta <= inicioDoProximoEvento + tolerancias.FechamentoCm;
                if (!cabe)
                {
                    avisos.Add($"{descricao}: a peça de T em {evento.No!.Posicao} não cabe entre os encontros vizinhos; T sem peça de T.");
                    continue;
                }

                FecharSegmento(evento.Inicio - junta, TipoDePonta.PecaFixa, evento.No?.Tipo);
                fixas.Add(new PecaFixaPosicionada(evento.PecaFixa, evento.Inicio, evento.No!));
                inicioDoSegmentoAtual = evento.Fim + junta;
                pontaDoSegmentoAtual = TipoDePonta.PecaFixa;
                noDoSegmentoAtual = evento.No?.Tipo;
            }

            FecharSegmento(posicaoDoFim, pontaDoFim, linha.NoFinal.Tipo);

            return new SegmentosDaFiada(linha, blocos, segmentos, fixas, avisos);
        }

        private static (double posicaoNaLinha, TipoDePonta tipo) Ponta(
            No no, string paredeDaPonta, bool ehOInicio, LinhaDeModulacao linha,
            IReadOnlyDictionary<string, EixoDeParede> paredes, Func<No, IReadOnlySet<string>> quemPassa,
            double junta, double senoMinimoParaSerReto, List<string> avisos)
        {
            var posicaoDoNo = ehOInicio ? 0.0 : linha.ComprimentoCm;
            var sentidoParaDentroDaLinha = ehOInicio ? 1.0 : -1.0;

            if (no.Tipo == TipoDeNo.PontaLivre)
                return (posicaoDoNo, TipoDePonta.Livre);

            var bracosDasOutras = no.Bracos.Where(braco => braco.ParedeId != paredeDaPonta).ToList();
            if (bracosDasOutras.Count == 0)
                return (posicaoDoNo, TipoDePonta.Livre);

            // Continuação que não virou linha única (espessuras diferentes): meia junta para cada lado.
            if (no.Tipo == TipoDeNo.Continuacao)
                return (posicaoDoNo + sentidoParaDentroDaLinha * junta / 2.0, TipoDePonta.Encontro);

            var espessuraDaOutra = bracosDasOutras.Max(braco => paredes[braco.ParedeId].EspessuraCm);
            var bracoTransversal = bracosDasOutras.OrderBy(braco => Math.Abs(linha.Direcao.Ponto(braco.Direcao))).First();
            var senoDoAngulo = Math.Abs(linha.Direcao.Vetorial(bracoTransversal.Direcao));
            var encontroReto = senoDoAngulo >= senoMinimoParaSerReto && no.Tipo != TipoDeNo.Irregular;

            if (!encontroReto)
            {
                var tipoDoEncontro = no.Tipo == TipoDeNo.Irregular ? "irregular" : "oblíquo";
                avisos.Add($"Linha {linha.Id}: ponta em encontro {tipoDoEncontro} em {no.Posicao}; a parede para na face, sem amarração.");

                var recuo = (espessuraDaOutra / 2.0 + junta) / Math.Max(senoDoAngulo, 0.1);
                return (posicaoDoNo + sentidoParaDentroDaLinha * recuo, TipoDePonta.Encontro);
            }

            if (quemPassa(no).Contains(paredeDaPonta))
                return (posicaoDoNo - sentidoParaDentroDaLinha * espessuraDaOutra / 2.0, TipoDePonta.Canto);

            return (posicaoDoNo + sentidoParaDentroDaLinha * (espessuraDaOutra / 2.0 + junta), TipoDePonta.Encontro);
        }
    }
}
