using JFSForge.Core.PrimeiraFiada.Configuracao;

namespace JFSForge.Core.PrimeiraFiada.Completar
{
    /// <summary>Uma parede no card (o nome é o que o usuário vê).</summary>
    public sealed record ParedeDoCard(string Id, string Nome);

    /// <summary>Uma fiada da pilha enviada à janela. Campos em minúscula: a janela devolve o mesmo objeto ao confirmar.</summary>
    public sealed record FiadaDoCard(string tipo, double alturaBlocoCm);

    /// <summary>Uma interferência (laje/patamar) no formato da janela. Todas as medidas em cm.</summary>
    public sealed record InterferenciaDoCard(
        string Id, string Tipo, double EspessuraCm, double BaseCm, double TopoCm,
        bool TrechoParcial, double TrechoCobreCm, double TrechoTotalCm, string Modo)
    {
        /// <summary>O modo que o motor sugere (a janela volta a ele em "Voltar à sugestão").</summary>
        public string ModoSugerido { get; init; } = Modo;
    }

    /// <summary>
    /// O que a janela "Completar fiadas" (D19) recebe de um grupo de paredes de mesma altura: a pilha semeada (editável),
    /// as interferências detectadas e os parâmetros para a janela refazer a conta ao vivo. É o contrato com o TypeScript
    /// (pages/CompletarFiadas/tipos.ts); o teste da janela confere que os dois lados têm os mesmos campos.
    /// </summary>
    public sealed record CardDeAltura(
        string Id,
        double AlturaCm,
        IReadOnlyList<ParedeDoCard> Paredes,
        bool TemAberturas,
        double AlturaDaFiadaCm,
        double JuntaCm,
        double BlocoDe11Cm,
        double MenorBlocoCm,
        bool ConsiderarBlocoDe11,
        IReadOnlyList<FiadaDoCard> Fiadas,
        IReadOnlyList<InterferenciaDoCard> Interferencias)
    {
        /// <summary>A pilha e os modos vieram da gravação desta variação (<see cref="VariacaoDoCompletar"/>), não do motor.</summary>
        public bool Gravada { get; init; }

        /// <summary>A pilha que o motor sugere (a janela volta a ela em "Voltar à sugestão").</summary>
        public IReadOnlyList<FiadaDoCard> FiadasSugeridas { get; init; } = Fiadas;

        /// <param name="temAberturas">A parede tem porta ou janela (para lembrar do compatibilizador).</param>
        /// <param name="nome">Nome da parede para o usuário (padrão: o id).</param>
        public static CardDeAltura De(
            GrupoDeAltura grupo,
            ConfiguracaoPrimeiraFiada configuracao,
            double juntaCm,
            Func<string, bool> temAberturas,
            IReadOnlyList<Interferencia> interferencias,
            Func<string, string>? nome = null)
            => new(
                grupo.Id,
                grupo.AlturaCm,
                grupo.Paredes.Select(id => new ParedeDoCard(id, nome?.Invoke(id) ?? id)).ToList(),
                grupo.Paredes.Any(temAberturas),
                configuracao.AlturaDaFiadaCm,
                juntaCm,
                configuracao.CompletarFiadas.AlturaDoBlocoEspecialCm,
                configuracao.CompletarFiadas.MenorBlocoEspecialCm,
                configuracao.CompletarFiadas.ConsiderarBlocoDe11,
                ComposicaoDeFiadas.Semear(grupo.Calculo).Select(fiada => new FiadaDoCard(TipoParaTexto(fiada.Tipo), fiada.AlturaBlocoCm)).ToList(),
                interferencias.Select(ParaOCard).ToList());

        public static string TipoParaTexto(TipoDeFiada tipo) => tipo switch
        {
            TipoDeFiada.Normal => "normal",
            TipoDeFiada.Bloco11 => "bloco11",
            _ => "custom",
        };

        public static TipoDeFiada TipoDoTexto(string texto) => texto switch
        {
            "bloco11" => TipoDeFiada.Bloco11,
            "custom" => TipoDeFiada.Custom,
            _ => TipoDeFiada.Normal,
        };

        private static InterferenciaDoCard ParaOCard(Interferencia i) => new(
            i.Id,
            i.Tipo == TipoDeInterferencia.Laje ? "Laje" : "Patamar",
            i.EspessuraCm, i.BaseCm, i.TopoCm, i.TrechoParcial, i.TrechoCobreCm, i.TrechoTotalCm,
            i.Modo == ModoDeInterferencia.Cortar ? "cortar" : "nascer");
    }
}
