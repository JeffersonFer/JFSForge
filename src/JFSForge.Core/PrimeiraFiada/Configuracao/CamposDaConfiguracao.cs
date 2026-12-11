using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Regras;
using JFSForge.Core.PrimeiraFiada.Regras.Amarracao;

namespace JFSForge.Core.PrimeiraFiada.Configuracao
{
    /// <summary>Faixa de um campo numérico da configuração, para a janela (limites, unidade, explicação, se é inteiro).</summary>
    public sealed record DescricaoDeCampo(double Minimo, double Maximo, double Fabrica, string Unidade, string Descricao, bool Inteiro = false)
    {
        public static DescricaoDeCampo De(FaixaValida faixa, bool inteiro = false)
            => new(faixa.Minimo, faixa.Maximo, faixa.Fabrica, faixa.Unidade, faixa.Descricao, inteiro);
    }

    /// <summary>Uma linha de blocos, para a janela: Id (chave nas tabelas), nome e o comprimento do inteiro (que não se desliga).</summary>
    public sealed record DescricaoDaLinha(string Id, string Nome, int ComprimentoDoInteiroCm);

    /// <summary>Uma regra (modulação ou amarração), para a janela listar com ligar/desligar.</summary>
    public sealed record DescricaoDeRegra(string Id, string Nome, string Descricao, string Tipo);

    /// <summary>
    /// Tudo o que a janela precisa saber além dos valores. <see cref="Campos"/>: campos gerais pelo caminho no JSON
    /// (ex.: "ForaDoModulo.JuntaMinimaIdealCm"). <see cref="CamposDaPeca"/>, <see cref="CamposDosPesos"/> e
    /// <see cref="CamposDosLimites"/>: pelo nome do campo, valem para todas as peças e linhas.
    /// </summary>
    public sealed record MetadadosDaJanela(
        IReadOnlyDictionary<string, DescricaoDeCampo> Campos,
        IReadOnlyDictionary<string, DescricaoDeCampo> CamposDaPeca,
        IReadOnlyDictionary<string, DescricaoDeCampo> CamposDosPesos,
        IReadOnlyDictionary<string, DescricaoDeCampo> CamposDosLimites,
        IReadOnlyList<DescricaoDeRegra> Regras,
        IReadOnlyList<DescricaoDaLinha> LinhasDeBlocos);

    /// <summary>
    /// Faixas, unidades e descrições de todos os campos numéricos e a lista de regras, para a janela de configurações.
    /// Fica no Core para cada faixa ter uma fonte só: a validação do C# e a da janela usam as mesmas.
    /// </summary>
    public static class CamposDaConfiguracao
    {
        public static MetadadosDaJanela Metadados() => new(Numericos(), DaPeca(), DosPesos(), DosLimites(), Regras(), LinhasDeBlocos());

        public static IReadOnlyList<DescricaoDaLinha> LinhasDeBlocos()
            => RegistroDeLinhas.Todas
                .Select(linha => new DescricaoDaLinha(linha.Id, linha.Nome, linha.Principal(PapelPeca.Inteiro)!.ComprimentoCm))
                .ToList();

        public static IReadOnlyDictionary<string, DescricaoDeCampo> Numericos() => new Dictionary<string, DescricaoDeCampo>
        {
            ["AlturaDaFiadaCm"] = DescricaoDeCampo.De(ConfiguracaoPrimeiraFiada.FaixaAlturaDaFiada),

            ["ForaDoModulo.FolgaMaximaCm"] = DescricaoDeCampo.De(OpcoesForaDoModulo.FaixaFolgaMaxima),
            ["ForaDoModulo.JuntaMinimaIdealCm"] = DescricaoDeCampo.De(OpcoesForaDoModulo.FaixaJuntaMinimaIdeal),
            ["ForaDoModulo.JuntaMaximaIdealCm"] = DescricaoDeCampo.De(OpcoesForaDoModulo.FaixaJuntaMaximaIdeal),
            ["ForaDoModulo.JuntaMinimaAceitaCm"] = DescricaoDeCampo.De(OpcoesForaDoModulo.FaixaJuntaMinimaAceita),
            ["ForaDoModulo.JuntaMaximaAceitaCm"] = DescricaoDeCampo.De(OpcoesForaDoModulo.FaixaJuntaMaximaAceita),

            ["Otimizacao.Limiar"] = DescricaoDeCampo.De(OpcoesDeOtimizacao.FaixaLimiar),

            ["CompletarFiadas.AlturaDoBlocoEspecialCm"] = DescricaoDeCampo.De(OpcoesDeCompletarFiadas.FaixaBlocoEspecial),
            ["CompletarFiadas.MenorBlocoEspecialCm"] = DescricaoDeCampo.De(OpcoesDeCompletarFiadas.FaixaMenorBloco),

            ["Edicao.PausaNaEdicaoDeNosSegundos"] = DescricaoDeCampo.De(OpcoesDaEdicao.FaixaPausaNaEdicaoDeNos),

            ["Tolerancias.ParalelismoGraus"] = DescricaoDeCampo.De(Tolerancias.FaixaParalelismo),
            ["Tolerancias.AgrupamentoDeNosCm"] = DescricaoDeCampo.De(Tolerancias.FaixaAgrupamentoDeNos),
            ["Tolerancias.PontaQuaseEncostadaCm"] = DescricaoDeCampo.De(Tolerancias.FaixaPontaQuaseEncostada),
            ["Tolerancias.MargemDeVizinhasCm"] = DescricaoDeCampo.De(Tolerancias.FaixaMargemDeVizinhas),
            ["Tolerancias.EspessuraDoNucleoCm"] = DescricaoDeCampo.De(Tolerancias.FaixaEspessuraDoNucleo),
            ["Tolerancias.FechamentoCm"] = DescricaoDeCampo.De(Tolerancias.FaixaFechamento),
        };

        /// <summary>Campos numéricos de cada peça da tabela (mesma faixa em todas as peças e linhas).</summary>
        public static IReadOnlyDictionary<string, DescricaoDeCampo> DaPeca() => new Dictionary<string, DescricaoDeCampo>
        {
            ["NoTrecho"] = DescricaoDeCampo.De(AjustesDaLinha.FaixaCusto),
            ["NaQuina"] = DescricaoDeCampo.De(AjustesDaLinha.FaixaCusto),
            ["NaPontaLivre"] = DescricaoDeCampo.De(AjustesDaLinha.FaixaCusto),
            ["NoBatente"] = DescricaoDeCampo.De(AjustesDaLinha.FaixaCusto),
            ["SobraNoBatente"] = DescricaoDeCampo.De(AjustesDaLinha.FaixaCusto),
            ["NoVao"] = DescricaoDeCampo.De(AjustesDaLinha.FaixaCusto),
            ["ForaDoMeioDaParede"] = DescricaoDeCampo.De(AjustesDaLinha.FaixaCusto),
            ["AoLadoDo54"] = DescricaoDeCampo.De(AjustesDaLinha.FaixaCusto),
            ["EncostadaNaQuina"] = DescricaoDeCampo.De(AjustesDaLinha.FaixaCusto),
            ["MaximoPorTrecho"] = DescricaoDeCampo.De(AjustesDaLinha.FaixaMaximoPorTrecho, inteiro: true),
        };

        public static IReadOnlyDictionary<string, DescricaoDeCampo> DosPesos() => new Dictionary<string, DescricaoDeCampo>
        {
            ["PorPecaUsada"] = DescricaoDeCampo.De(AjustesDaLinha.FaixaCusto),
            ["PorCentimetroDeFolga"] = DescricaoDeCampo.De(AjustesDaLinha.FaixaCusto),
            ["PecaRuimNoBatente"] = DescricaoDeCampo.De(AjustesDaLinha.FaixaCusto),
            ["JuntaAlteradaLongeDoBatente"] = DescricaoDeCampo.De(AjustesDaLinha.FaixaCusto),
            ["PorCentimetroDeJuntaVariavel"] = DescricaoDeCampo.De(AjustesDaLinha.FaixaCusto),
            ["JuntaForaDaFaixaIdeal"] = DescricaoDeCampo.De(AjustesDaLinha.FaixaCusto),
            ["JuntaAPrumo"] = DescricaoDeCampo.De(AjustesDaLinha.FaixaCusto),
            ["JuntaAPrumoAteCm"] = DescricaoDeCampo.De(AjustesDaLinha.FaixaDistanciaEntreJuntas),
            ["AmarracaoFraca"] = DescricaoDeCampo.De(AjustesDaLinha.FaixaCusto),
            ["AmarracaoFracaAteCm"] = DescricaoDeCampo.De(AjustesDaLinha.FaixaDistanciaEntreJuntas),
            ["AmarracaoMenorQueMeioBloco"] = DescricaoDeCampo.De(AjustesDaLinha.FaixaCusto),
        };

        public static IReadOnlyDictionary<string, DescricaoDeCampo> DosLimites() => new Dictionary<string, DescricaoDeCampo>
        {
            ["EspeciaisPorTrecho"] = DescricaoDeCampo.De(AjustesDaLinha.FaixaEspeciaisPorTrecho, inteiro: true),
            ["EspeciaisNoMeio"] = DescricaoDeCampo.De(AjustesDaLinha.FaixaEspeciaisNoMeio, inteiro: true),
            ["DefasagemDaSegundaFiadaCm"] = DescricaoDeCampo.De(AjustesDaLinha.FaixaDefasagem),
            ["DeslocamentoMaximoDaPecaDeTCm"] = DescricaoDeCampo.De(AjustesDaLinha.FaixaDeslocamentoDaPecaDeT),
        };

        public static IReadOnlyList<DescricaoDeRegra> Regras()
            => RegistroDeRegras.Todas()
                .Select(regra => new DescricaoDeRegra(regra.Id, regra.Nome, regra.Descricao, regra.Tipo == TipoDeRegra.Restricao ? "Restricao" : "Preferencia"))
                .Concat(RegistroDeRegrasDeAmarracao.Todas.Select(regra => new DescricaoDeRegra(regra.Id, regra.Nome, regra.Descricao, "Amarracao")))
                .ToList();
    }
}
