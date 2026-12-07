using System.Text.RegularExpressions;

namespace JFSForge.Core.Elevacoes
{
    /// <summary>Um formato de folha que o Organizar pode usar: um tipo de carimbo (família de folha) e o tamanho dele, em cm.</summary>
    public sealed class FormatoDeFolha
    {
        /// <summary>Id do tipo do carimbo (FamilySymbol) no projeto.</summary>
        public long Id { get; set; }
        public double LarguraCm { get; set; }
        public double AlturaCm { get; set; }

        public double Area => LarguraCm * AlturaCm;
    }

    /// <summary>
    /// Escolhas das folhas de elevações, gravadas no projeto. A folha inicial (criada pelo usuário, com número) destrava a
    /// montagem e dá o número e o nome das folhas. Formatos: os carimbos que podem ser usados (o maior enche as folhas; a
    /// última reduz para o menor que cabe o resto). Medidas em cm de papel a partir da borda do carimbo: margens; o
    /// quadro do carimbo, que parte do canto inferior direito; e, se ligado, a faixa do quantitativo na última folha, que
    /// parte da borda direita e ocupa a altura toda.
    /// </summary>
    public sealed class ConfiguracaoDasFolhas
    {
        /// <summary>Id da folha inicial; null = ainda não escolhida (a montagem fica travada).</summary>
        public long? FolhaInicial { get; set; }

        public List<FormatoDeFolha> Formatos { get; set; } = new();

        public double MargemEsquerdaCm { get; set; } = 2.5;
        public double MargemDireitaCm { get; set; } = 1;
        public double MargemSuperiorCm { get; set; } = 1;
        public double MargemInferiorCm { get; set; } = 1;
        /// <summary>Entre as vistas de uma linha.</summary>
        public double EspacamentoHorizontalCm { get; set; } = 1;
        /// <summary>Entre as linhas.</summary>
        public double EspacamentoVerticalCm { get; set; } = 1;

        /// <summary>O quadro do carimbo, a partir do canto inferior direito: nenhuma vista entra nele.</summary>
        public double CarimboLarguraCm { get; set; } = 18;
        public double CarimboAlturaCm { get; set; } = 12;

        /// <summary>Faixa livre para o quantitativo na última folha, a partir da borda direita (altura toda).</summary>
        public bool Quantitativo { get; set; }
        public double QuantitativoLarguraCm { get; set; } = 28;

        /// <summary>
        /// Na linha, as vistas que sabem onde fica a cota de referência alinham por ela (os níveis ficam na mesma altura,
        /// como o Revit faz ao arrastar uma ao lado da outra); desligado, ou sem a cota, alinham pela base da crop.
        /// </summary>
        public bool AlinharPeloNivel { get; set; } = true;

        /// <summary>Tipo de vista na folha (o do título) das elevações; null = o que elas já tinham nas folhas (ou o padrão).</summary>
        public long? TipoDoTitulo { get; set; }

        /// <summary>
        /// Posição do centro do título em % da meia crop, a partir do centro da crop: horizontal negativo vai para a
        /// esquerda e positivo para a direita; vertical negativo para baixo e positivo para cima. 100% e 100% = quina
        /// superior direita da crop.
        /// </summary>
        public double TituloHorizontalPct { get; set; }
        public double TituloVerticalPct { get; set; }

        public const double LimiteDoTituloPct = 1000;

        /// <summary>O que impede gravar; null se está boa.</summary>
        public string? Problema()
        {
            if (new[] { MargemEsquerdaCm, MargemDireitaCm, MargemSuperiorCm, MargemInferiorCm, EspacamentoHorizontalCm, EspacamentoVerticalCm, CarimboLarguraCm, CarimboAlturaCm, QuantitativoLarguraCm }
                .Any(valor => valor < 0 || valor > 200))
                return "As medidas das folhas vão de 0 a 200 cm.";
            if (new[] { TituloHorizontalPct, TituloVerticalPct }.Any(valor => Math.Abs(valor) > LimiteDoTituloPct))
                return $"A posição do título vai de -{LimiteDoTituloPct} a {LimiteDoTituloPct} %.";
            return null;
        }

        /// <summary>Onde vai o centro do título, dada a crop (esquerda, baixo, direita, topo; Y para cima), na mesma unidade dela.</summary>
        public (double X, double Y) CentroDoTitulo(double esquerda, double baixo, double direita, double topo) =>
            ((esquerda + direita) / 2 + (direita - esquerda) / 2 * TituloHorizontalPct / 100,
             (baixo + topo) / 2 + (topo - baixo) / 2 * TituloVerticalPct / 100);

        /// <summary>A área útil do formato (sem as margens), em cm; os quadros que ficam livres estão em <see cref="Livres"/>.</summary>
        public (double Largura, double Altura) AreaUtil(FormatoDeFolha formato) =>
            (formato.LarguraCm - MargemEsquerdaCm - MargemDireitaCm, formato.AlturaCm - MargemSuperiorCm - MargemInferiorCm);

        /// <summary>
        /// Os quadros livres dentro da área útil do formato: o carimbo e, na última folha com quantitativo, a faixa dele.
        /// </summary>
        public List<QuadroLivre> Livres(FormatoDeFolha formato, bool ultima)
        {
            var (_, altura) = AreaUtil(formato);
            var livres = new List<QuadroLivre>();
            var carimbo = (Largura: CarimboLarguraCm - MargemDireitaCm, Altura: CarimboAlturaCm - MargemInferiorCm);
            if (carimbo.Largura > 0 && carimbo.Altura > 0)
                livres.Add(new QuadroLivre(carimbo.Largura, altura - carimbo.Altura, altura));
            if (ultima && Quantitativo && QuantitativoLarguraCm - MargemDireitaCm > 0)
                livres.Add(new QuadroLivre(QuantitativoLarguraCm - MargemDireitaCm, 0, altura));
            return livres;
        }
    }

    /// <summary>
    /// Um quadro da área útil onde não vai vista, encostado na borda direita: a largura a partir da direita e a faixa de
    /// altura que ocupa (Topo e Base em cm a partir do topo da área útil).
    /// </summary>
    public sealed record QuadroLivre(double LarguraDaDireita, double Topo, double Base);

    /// <summary>
    /// Uma vista a pôr na folha: o retângulo da crop dela no papel, em cm (o título não conta). Nivel: do topo da crop
    /// até a linha da cota de referência do modelo, em cm de papel (para baixo; pode cair fora da crop); null = não se sabe.
    /// </summary>
    public sealed record VistaAMontar(long Id, double Largura, double Altura, double? Nivel = null);

    /// <summary>
    /// Onde a vista fica na folha: canto superior esquerdo do retângulo dela, em cm a partir do canto superior esquerdo
    /// da área útil (Topo cresce para baixo).
    /// </summary>
    public sealed record VistaNaFolha(long Id, double Esquerda, double Topo);

    /// <summary>Uma folha montada: o formato (Id do carimbo) e as vistas nela.</summary>
    public sealed record FolhaMontada(long Formato, List<VistaNaFolha> Vistas);

    /// <summary>
    /// As folhas montadas, na ordem. MaioresQueAArea: vistas que não cabem nem numa folha vazia do maior formato (cada uma
    /// vai sozinha). QuantitativoSemEspaco: a última folha não conseguiu deixar a faixa do quantitativo livre.
    /// </summary>
    public sealed record Montagem(List<FolhaMontada> Folhas, List<long> MaioresQueAArea, bool QuantitativoSemEspaco);

    /// <summary>
    /// Distribui as vistas nas folhas em linhas, de cima para baixo. Cada linha percorre a fila (na ordem da numeração)
    /// e põe a primeira vista que cabe na largura que sobra (sem entrar no carimbo nem na faixa do quantitativo) e na
    /// altura que sobra; as que não cabem são puladas e a próxima linha recomeça do começo da fila, pelas puladas. As
    /// folhas usam o maior formato; quando o que falta cabe numa folha só, ela é a última, no menor formato em que tudo
    /// cabe (com a faixa do quantitativo, se ligada). Dentro da linha as vistas alinham pelo nível (a cota de referência do
    /// modelo na mesma altura) ou, sem ele, pela base. Refazer dá
    /// sempre o mesmo resultado.
    /// </summary>
    public static class MontagemDeFolhas
    {
        private const double Folga = 1e-6;

        public static Montagem Montar(IReadOnlyList<VistaAMontar> vistas, IReadOnlyList<FormatoDeFolha> formatos, ConfiguracaoDasFolhas configuracao)
        {
            if (formatos.Count == 0)
                throw new ArgumentException("Nenhum formato de folha.", nameof(formatos));

            var doMenorAoMaior = formatos.OrderBy(formato => formato.Area).ToList();
            var maior = doMenorAoMaior[^1];
            var fila = vistas.ToList();
            var folhas = new List<FolhaMontada>();
            var maiores = new List<long>();
            var semEspaco = false;

            while (fila.Count > 0)
            {
                // O resto cabe numa folha só: é a última, no menor formato que leva tudo.
                if (doMenorAoMaior.Select(formato => (Formato: formato, Vistas: Montar(fila, formato, configuracao, ultima: true)))
                        .FirstOrDefault(tentativa => tentativa.Vistas.Count == fila.Count) is { Formato: not null } ultima)
                {
                    folhas.Add(new FolhaMontada(ultima.Formato.Id, ultima.Vistas));
                    break;
                }

                var folha = Montar(fila, maior, configuracao, ultima: false);
                if (folha.Count == 0)
                {
                    // Nem numa folha vazia do maior formato: vai sozinha, encostada no canto (o usuário decide o que fazer).
                    folha.Add(new VistaNaFolha(fila[0].Id, 0, 0));
                    maiores.Add(fila[0].Id);
                }
                else if (folha.Count == fila.Count)
                {
                    // Coube tudo, mas sem a faixa do quantitativo: devolve as últimas até elas caberem numa última folha com ela.
                    var devolvidas = Devolver(fila, folha, doMenorAoMaior, configuracao);
                    if (devolvidas.Count == 0)
                        semEspaco = true;
                    folha = folha.Where(vista => !devolvidas.Contains(vista.Id)).ToList();
                }

                folhas.Add(new FolhaMontada(maior.Id, folha));
                var colocadas = folha.Select(vista => vista.Id).ToHashSet();
                fila.RemoveAll(vista => colocadas.Contains(vista.Id));
            }
            return new Montagem(folhas, maiores, semEspaco);
        }

        /// <summary>
        /// As últimas vistas colocadas (de trás para a frente) que, tiradas da folha, cabem juntas numa última folha com
        /// a faixa do quantitativo. Vazio se nem tirando todas menos uma dá.
        /// </summary>
        private static HashSet<long> Devolver(
            List<VistaAMontar> fila, List<VistaNaFolha> folha, List<FormatoDeFolha> doMenorAoMaior, ConfiguracaoDasFolhas configuracao)
        {
            for (var quantas = 1; quantas < folha.Count; quantas++)
            {
                var ids = folha.Skip(folha.Count - quantas).Select(vista => vista.Id).ToHashSet();
                var resto = fila.Where(vista => ids.Contains(vista.Id)).ToList();
                if (doMenorAoMaior.Any(formato => Montar(resto, formato, configuracao, ultima: true).Count == resto.Count))
                    return ids;
            }
            return new HashSet<long>();
        }

        /// <summary>Uma folha do formato com o que couber da fila, linha a linha (a fila não muda).</summary>
        private static List<VistaNaFolha> Montar(List<VistaAMontar> fila, FormatoDeFolha formato, ConfiguracaoDasFolhas configuracao, bool ultima)
        {
            var (largura, altura) = configuracao.AreaUtil(formato);
            var livres = configuracao.Livres(formato, ultima);
            var (horizontal, vertical) = (configuracao.EspacamentoHorizontalCm, configuracao.EspacamentoVerticalCm);
            var restantes = fila.ToList();
            var folha = new List<VistaNaFolha>();
            var topo = 0.0;

            while (restantes.Count > 0)
            {
                var linha = new List<(VistaAMontar Vista, double Esquerda)>();
                foreach (var vista in restantes)
                {
                    var esquerda = linha.Count == 0 ? 0 : linha[^1].Esquerda + linha[^1].Vista.Largura + horizontal;
                    var novaAltura = Arranjar(linha.Select(item => item.Vista).Append(vista), configuracao.AlinharPeloNivel).Altura;
                    // A vista mais à direita da linha é a nova; a linha toda (pela altura nova) não pode entrar num quadro livre.
                    if (topo + novaAltura <= altura + Folga && esquerda + vista.Largura <= Limite(largura, livres, topo, topo + novaAltura) + Folga)
                    {
                        linha.Add((vista, esquerda));
                    }
                }
                if (linha.Count == 0)
                    break;

                var (alturaDaLinha, topoNaLinha) = Arranjar(linha.Select(item => item.Vista), configuracao.AlinharPeloNivel);
                folha.AddRange(linha.Select(item => new VistaNaFolha(item.Vista.Id, item.Esquerda, topo + topoNaLinha(item.Vista))));
                restantes.RemoveAll(vista => linha.Any(item => item.Vista.Id == vista.Id));
                topo += alturaDaLinha + vertical;
            }
            return folha;
        }

        /// <summary>
        /// A altura da linha e o topo de cada vista dentro dela. As que têm nível (e com o alinhamento ligado) ficam com a
        /// cota de referência na mesma linha; o bloco delas e as demais encostam na base da linha.
        /// </summary>
        private static (double Altura, Func<VistaAMontar, double> TopoNaLinha) Arranjar(IEnumerable<VistaAMontar> vistas, bool alinhar)
        {
            var todas = vistas.ToList();
            var comNivel = alinhar ? todas.Where(vista => vista.Nivel != null).ToList() : new List<VistaAMontar>();
            var acima = comNivel.Count == 0 ? 0 : comNivel.Max(vista => vista.Nivel!.Value);
            var abaixo = comNivel.Count == 0 ? 0 : comNivel.Max(vista => vista.Altura - vista.Nivel!.Value);
            var altura = todas.Where(vista => !comNivel.Contains(vista)).Select(vista => vista.Altura)
                .Append(comNivel.Count == 0 ? 0 : acima + abaixo)
                .Max();
            var referencia = altura - abaixo;
            return (altura, vista => comNivel.Contains(vista) ? referencia - vista.Nivel!.Value : altura - vista.Altura);
        }

        /// <summary>Até onde a linha (de <paramref name="topo"/> a <paramref name="baseDaLinha"/>) pode ir sem entrar num quadro livre.</summary>
        private static double Limite(double largura, List<QuadroLivre> livres, double topo, double baseDaLinha) =>
            largura - livres.Where(livre => livre.Topo < baseDaLinha - Folga && livre.Base > topo + Folga)
                .Select(livre => livre.LarguraDaDireita)
                .DefaultIfEmpty(0)
                .Max();
    }

    /// <summary>Ordem e numeração de folhas e vistas como as pessoas leem: "EL-2" antes de "EL-10".</summary>
    public static class OrdemNatural
    {
        private static readonly Regex Pedacos = new(@"\d+|\D+", RegexOptions.Compiled);

        public static readonly IComparer<string> Comparador = Comparer<string>.Create(Comparar);

        public static int Comparar(string? a, string? b)
        {
            var pedacosA = Pedacos.Matches(a ?? string.Empty);
            var pedacosB = Pedacos.Matches(b ?? string.Empty);
            for (var i = 0; i < Math.Min(pedacosA.Count, pedacosB.Count); i++)
            {
                var (x, y) = (pedacosA[i].Value, pedacosB[i].Value);
                var comparacao = char.IsDigit(x[0]) && char.IsDigit(y[0])
                    ? CompararNumeros(x, y)
                    : string.Compare(x, y, StringComparison.CurrentCultureIgnoreCase);
                if (comparacao != 0)
                    return comparacao;
            }
            return pedacosA.Count.CompareTo(pedacosB.Count);
        }

        private static int CompararNumeros(string x, string y)
        {
            var (semZerosX, semZerosY) = (x.TrimStart('0'), y.TrimStart('0'));
            return semZerosX.Length != semZerosY.Length
                ? semZerosX.Length.CompareTo(semZerosY.Length)
                : string.CompareOrdinal(semZerosX, semZerosY);
        }

        /// <summary>
        /// O número de folha seguinte a <paramref name="numero"/> que ainda não existe: soma 1 no último número, com os
        /// mesmos dígitos ("EL-09" → "EL-10", "A1.02" → "A1.03"); sem número, acrescenta "-2", "-3"...
        /// </summary>
        public static string ProximoNumero(string numero, IEnumerable<string> existentes)
        {
            var usados = new HashSet<string>(existentes, StringComparer.CurrentCultureIgnoreCase);
            var ultimo = Regex.Match(numero, @"(\d+)(?!.*\d)");
            string Com(long valor) => ultimo.Success
                ? numero[..ultimo.Index] + valor.ToString().PadLeft(ultimo.Length, '0') + numero[(ultimo.Index + ultimo.Length)..]
                : $"{numero}-{valor}";

            var proximo = ultimo.Success ? long.Parse(ultimo.Value) + 1 : 2;
            while (usados.Contains(Com(proximo)))
                proximo++;
            return Com(proximo);
        }
    }
}
