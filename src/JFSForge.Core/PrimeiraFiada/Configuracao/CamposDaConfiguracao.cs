using JFSForge.Core.PrimeiraFiada.Regras;
using JFSForge.Core.PrimeiraFiada.Regras.Amarracao;

namespace JFSForge.Core.PrimeiraFiada.Configuracao
{
    /// <summary>Faixa de um campo numérico da configuração, para a janela (limites, unidade, explicação).</summary>
    public sealed record DescricaoDeCampo(double Minimo, double Maximo, double Fabrica, string Unidade, string Descricao)
    {
        public static DescricaoDeCampo De(FaixaValida faixa) => new(faixa.Minimo, faixa.Maximo, faixa.Fabrica, faixa.Unidade, faixa.Descricao);
    }

    /// <summary>Uma regra (modulação ou amarração), para a janela listar com ligar/desligar.</summary>
    public sealed record DescricaoDeRegra(string Id, string Nome, string Descricao, string Tipo);

    /// <summary>
    /// O que a janela de configurações precisa saber além dos valores: faixa de cada campo numérico (pelo caminho no JSON,
    /// ex.: "ForaDoModulo.JuntaMinimaIdealCm") e a lista de regras. Fica no Core para a faixa ter uma fonte só: mudou a
    /// faixa no código, a janela acompanha.
    /// </summary>
    public static class CamposDaConfiguracao
    {
        public static IReadOnlyDictionary<string, DescricaoDeCampo> Numericos() => new Dictionary<string, DescricaoDeCampo>
        {
            ["AlturaDaFiadaCm"] = DescricaoDeCampo.De(ConfiguracaoPrimeiraFiada.FaixaAlturaDaFiada),

            ["ForaDoModulo.FolgaMaximaCm"] = DescricaoDeCampo.De(OpcoesForaDoModulo.FaixaFolgaMaxima),
            ["ForaDoModulo.JuntaMinimaIdealCm"] = DescricaoDeCampo.De(OpcoesForaDoModulo.FaixaJuntaMinimaIdeal),
            ["ForaDoModulo.JuntaMaximaIdealCm"] = DescricaoDeCampo.De(OpcoesForaDoModulo.FaixaJuntaMaximaIdeal),
            ["ForaDoModulo.JuntaMinimaAceitaCm"] = DescricaoDeCampo.De(OpcoesForaDoModulo.FaixaJuntaMinimaAceita),
            ["ForaDoModulo.JuntaMaximaAceitaCm"] = DescricaoDeCampo.De(OpcoesForaDoModulo.FaixaJuntaMaximaAceita),

            ["Otimizacao.Limiar"] = DescricaoDeCampo.De(OpcoesDeOtimizacao.FaixaLimiar),

            ["Tolerancias.ParalelismoGraus"] = DescricaoDeCampo.De(Tolerancias.FaixaParalelismo),
            ["Tolerancias.AgrupamentoDeNosCm"] = DescricaoDeCampo.De(Tolerancias.FaixaAgrupamentoDeNos),
            ["Tolerancias.PontaQuaseEncostadaCm"] = DescricaoDeCampo.De(Tolerancias.FaixaPontaQuaseEncostada),
            ["Tolerancias.MargemDeVizinhasCm"] = DescricaoDeCampo.De(Tolerancias.FaixaMargemDeVizinhas),
            ["Tolerancias.EspessuraDoNucleoCm"] = DescricaoDeCampo.De(Tolerancias.FaixaEspessuraDoNucleo),
            ["Tolerancias.FechamentoCm"] = DescricaoDeCampo.De(Tolerancias.FaixaFechamento),
        };

        public static IReadOnlyList<DescricaoDeRegra> Regras()
            => RegistroDeRegras.Todas()
                .Select(regra => new DescricaoDeRegra(regra.Id, regra.Nome, regra.Descricao, regra.Tipo == TipoDeRegra.Restricao ? "Restricao" : "Preferencia"))
                .Concat(RegistroDeRegrasDeAmarracao.Todas.Select(regra => new DescricaoDeRegra(regra.Id, regra.Nome, regra.Descricao, "Amarracao")))
                .ToList();
    }
}
