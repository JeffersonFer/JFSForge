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
        public static SegmentosDaFiada Montar(
            LinhaDeModulacao linha,
            LinhaDeBlocos blocos,
            IReadOnlyDictionary<string, EixoDeParede> paredes,
            Func<No, IReadOnlySet<string>> quemPassa,
            Tolerancias tolerancias,
            string descricao)
        {
            var avisos = new List<string>();
            var junta = blocos.JuntaCm;
            // Encontro "reto": ângulo entre as paredes a até a tolerância de 90°, ou seja, |seno| ≥ cos(tolerância).
            var cosReto = Math.Cos(tolerancias.ParalelismoGraus * Math.PI / 180.0);

            // Pontas da linha.
            var (inicioPos, inicioTipo) = Ponta(linha.NoInicial, linha.Partes[0].ParedeId, ehInicio: true, linha, paredes, quemPassa, junta, cosReto, avisos);
            var (fimPos, fimTipo) = Ponta(linha.NoFinal, linha.Partes[^1].ParedeId, ehInicio: false, linha, paredes, quemPassa, junta, cosReto, avisos);

            // Eventos internos: cortes e peças fixas.
            var cortes = new List<(double a, double b)>();
            var fixasPropostas = new List<(double a, double b, PecaDaLinha peca, No no)>();

            var indice = 0;
            foreach (var (no, posicao) in linha.NosInternos())
            {
                var paredesAqui = new HashSet<string> { linha.Partes[indice].ParedeId, linha.Partes[indice + 1].ParedeId };
                indice++;

                if (no.Tipo == TipoDeNo.Continuacao)
                    continue;

                var outros = no.Bracos.Where(b => !paredesAqui.Contains(b.ParedeId)).ToList();
                if (outros.Count == 0)
                    continue;

                var espOutra = outros.Max(b => paredes[b.ParedeId].EspessuraCm);
                var seno = Math.Abs(linha.Direcao.Vetorial(outros[0].Direcao));
                var reto = seno >= cosReto;
                var passa = quemPassa(no).Overlaps(paredesAqui);

                if (!reto)
                    avisos.Add($"{descricao}: encontro oblíquo em {no.Posicao} ({no.Tipo}); amarração oblíqua não é modulada.");

                if (passa)
                {
                    var pecaT = blocos.Principal(PapelPeca.T);

                    if (no.Tipo == TipoDeNo.T && reto && pecaT != null)
                    {
                        var meia = pecaT.ComprimentoCm / 2.0;
                        fixasPropostas.Add((posicao - meia, posicao + meia, pecaT, no));
                    }
                }
                else
                {
                    var meiaLargura = (espOutra / 2.0 + junta) / (reto ? 1.0 : Math.Max(seno, 0.1));
                    cortes.Add((posicao - meiaLargura, posicao + meiaLargura));
                }
            }

            // Montagem dos segmentos, da esquerda para a direita.
            var eventos = cortes.Select(c => (a: c.a, b: c.b, fixa: ((PecaDaLinha peca, No no)?)null))
                .Concat(fixasPropostas.Select(f => (a: f.a, b: f.b, fixa: ((PecaDaLinha peca, No no)?)(f.peca, f.no))))
                .OrderBy(e => e.a)
                .ToList();

            var segmentos = new List<SegmentoPosicionado>();
            var fixas = new List<PecaFixaPosicionada>();
            var atual = inicioPos;
            var tipoAtual = inicioTipo;
            var parte = 1;

            void Fechar(double ate, TipoDePonta tipoFim)
            {
                var comprimento = ate - atual;

                if (comprimento < -tolerancias.FechamentoCm)
                {
                    avisos.Add($"{descricao}: segmento com comprimento negativo ({comprimento:0.#} cm) em {atual:0.#}; ignorado.");
                    return;
                }

                if (comprimento > tolerancias.FechamentoCm)
                {
                    var seg = new SegmentoDeModulacao(blocos, comprimento, tipoAtual, tipoFim, $"{descricao}, parte {parte}");
                    segmentos.Add(new SegmentoPosicionado(seg, atual));
                    parte++;
                }
            }

            for (var i = 0; i < eventos.Count; i++)
            {
                var (a, b, fixa) = eventos[i];
                var limiteSeguinte = i + 1 < eventos.Count ? eventos[i + 1].a : fimPos;

                if (fixa == null)
                {
                    Fechar(a, TipoDePonta.Encontro);
                    atual = b;
                    tipoAtual = TipoDePonta.Encontro;
                    continue;
                }

                var cabe = a - junta >= atual - tolerancias.FechamentoCm && b + junta <= limiteSeguinte + tolerancias.FechamentoCm;
                if (!cabe)
                {
                    avisos.Add($"{descricao}: a peça de T em {fixa.Value.no.Posicao} não cabe entre os encontros vizinhos; T sem peça de T.");
                    continue;
                }

                Fechar(a - junta, TipoDePonta.PecaFixa);
                fixas.Add(new PecaFixaPosicionada(fixa.Value.peca, a, fixa.Value.no));
                atual = b + junta;
                tipoAtual = TipoDePonta.PecaFixa;
            }

            Fechar(fimPos, fimTipo);

            return new SegmentosDaFiada(linha, blocos, segmentos, fixas, avisos);
        }

        private static (double posicao, TipoDePonta tipo) Ponta(
            No no, string paredeDaPonta, bool ehInicio, LinhaDeModulacao linha,
            IReadOnlyDictionary<string, EixoDeParede> paredes, Func<No, IReadOnlySet<string>> quemPassa,
            double junta, double cosReto, List<string> avisos)
        {
            var noNo = ehInicio ? 0.0 : linha.ComprimentoCm;
            var sinal = ehInicio ? 1.0 : -1.0; // para dentro da linha

            if (no.Tipo == TipoDeNo.PontaLivre)
                return (noNo, TipoDePonta.Livre);

            var outros = no.Bracos.Where(b => b.ParedeId != paredeDaPonta).ToList();
            if (outros.Count == 0)
                return (noNo, TipoDePonta.Livre);

            // Continuação que não virou linha única (espessuras diferentes): meia junta para cada lado.
            if (no.Tipo == TipoDeNo.Continuacao)
                return (noNo + sinal * junta / 2.0, TipoDePonta.Encontro);

            var espOutra = outros.Max(b => paredes[b.ParedeId].EspessuraCm);
            var transversal = outros.OrderBy(b => Math.Abs(linha.Direcao.Ponto(b.Direcao))).First();
            var seno = Math.Abs(linha.Direcao.Vetorial(transversal.Direcao));
            var reto = seno >= cosReto && no.Tipo != TipoDeNo.Irregular;

            if (!reto)
            {
                avisos.Add($"Linha {linha.Id}: ponta em encontro {(no.Tipo == TipoDeNo.Irregular ? "irregular" : "oblíquo")} em {no.Posicao}; " +
                           "a parede para na face, sem amarração.");
                var recuo = (espOutra / 2.0 + junta) / Math.Max(seno, 0.1);
                return (noNo + sinal * recuo, TipoDePonta.Encontro);
            }

            if (quemPassa(no).Contains(paredeDaPonta))
                return (noNo - sinal * espOutra / 2.0, TipoDePonta.Canto);

            return (noNo + sinal * (espOutra / 2.0 + junta), TipoDePonta.Encontro);
        }
    }
}
