using System.Text.Json.Serialization;

namespace JFSForge.Core.Niveis;

/// <summary>Configuração da ferramenta, guardada no projeto (JSON).</summary>
public sealed class ConfiguracaoDeNiveis
{
    public const string PadraoDoComentarioDasVigas = "Viga de concreto";

    public ReferenciaDeCota Referencia { get; set; } = ReferenciaDeCota.PontoBase;

    public int PrecisaoMm { get; set; } = AgrupadorDeNiveis.PrecisaoPadrao;

    public bool IncluirPisos { get; set; } = true;

    public bool IncluirVigas { get; set; } = true;

    /// <summary>Comentário de tipo que marca as vigas no Quadro estrutural (mesma regra do Unir Estrutura).</summary>
    public string ComentarioDasVigas { get; set; } = PadraoDoComentarioDasVigas;

    /// <summary>Tipos de vista que recebem os filtros de nível (todas as vistas do projeto de cada tipo marcado).</summary>
    public VistasDosFiltros VistasDosFiltros { get; set; } = new();

    /// <summary>Id do tipo de cota de nível (spot elevation) dos pisos; null = o padrão do projeto.</summary>
    public long? TipoDeCotaDosPisos { get; set; }

    /// <summary>Id do tipo de cota de nível das vigas; null = o mesmo dos pisos.</summary>
    public long? TipoDeCotaDasVigas { get; set; }

    /// <summary>Cor escolhida por nível: cota em mm (texto, <see cref="PaletaDeNiveis.Chave"/>) → "#RRGGBB".</summary>
    public Dictionary<string, string> Cores { get; set; } = new();

    /// <summary>Usadas na ordem pelos níveis sem cor escolhida; acabadas, as cores ficam aleatórias.</summary>
    public List<string> CoresPreferenciais { get; set; } = PaletaDeNiveis.Preferenciais.ToList();

    /// <summary>Cotas (mm) dos níveis sem cor: o filtro existe mas não sobrepõe nada (fica a cor do modelo de vista) e a legenda mostra a forma vazia.</summary>
    public List<int> NaoColorir { get; set; } = new();

    public ConfiguracaoDaLegenda Legenda { get; set; } = new();

    /// <summary>O comentário das vigas sem espaços nas pontas; vazio volta ao padrão.</summary>
    [JsonIgnore]
    public string ComentarioDasVigasEmUso =>
        string.IsNullOrWhiteSpace(ComentarioDasVigas) ? PadraoDoComentarioDasVigas : ComentarioDasVigas.Trim();

    /// <summary>
    /// Deixa a configuração consistente depois de lida (do projeto ou da janela): campos que faltam voltam ao padrão,
    /// cores inválidas saem, cores em maiúsculas. Devolve ela mesma.
    /// </summary>
    public ConfiguracaoDeNiveis Normalizar()
    {
        PrecisaoMm = AgrupadorDeNiveis.PrecisaoValida(PrecisaoMm);
        ComentarioDasVigas ??= PadraoDoComentarioDasVigas;
        VistasDosFiltros ??= new VistasDosFiltros();
        Legenda ??= new ConfiguracaoDaLegenda();
        Legenda.Titulo ??= "";
        Cores = (Cores ?? new Dictionary<string, string>())
            .Where(par => PaletaDeNiveis.EhCor(par.Value))
            .ToDictionary(par => par.Key, par => par.Value.ToUpperInvariant());
        CoresPreferenciais = (CoresPreferenciais ?? new List<string>())
            .Where(PaletaDeNiveis.EhCor)
            .Select(cor => cor.ToUpperInvariant())
            .ToList();
        NaoColorir = (NaoColorir ?? new List<int>()).Distinct().ToList();
        return this;
    }
}

public enum FormaDaLegenda
{
    Retangulo,
    Circulo,
}

/// <summary>Como a legenda é desenhada.</summary>
public sealed class ConfiguracaoDaLegenda
{
    public const string NomePadrao = "LEGENDA DE NÍVEIS";
    public const string TituloPadrao = "NÍVEIS DE PISOS E VIGAS";

    /// <summary>
    /// Nome da vista de legenda, que o usuário cria no projeto (a ferramenta não cria vistas): a cada rodada o que a
    /// ferramenta desenhou nela é refeito.
    /// </summary>
    public string Nome { get; set; } = NomePadrao;

    /// <summary>Texto do título; vazio = sem título.</summary>
    public string Titulo { get; set; } = TituloPadrao;

    public FormaDaLegenda Forma { get; set; } = FormaDaLegenda.Retangulo;

    /// <summary>Tipo de texto do título; null = o padrão do projeto.</summary>
    public long? TipoDeTextoDoTitulo { get; set; }

    /// <summary>Tipo de texto das cotas dos níveis; null = o padrão do projeto.</summary>
    public long? TipoDeTextoDosNiveis { get; set; }

    /// <summary>Estilo de linha que contorna as regiões preenchidas; null = linhas médias.</summary>
    public long? LinhaDaBorda { get; set; }

    /// <summary>O nome sem espaços nas pontas; vazio volta ao padrão.</summary>
    [JsonIgnore]
    public string NomeEmUso => string.IsNullOrWhiteSpace(Nome) ? NomePadrao : Nome.Trim();
}

/// <summary>Em quais tipos de vista os filtros de nível entram.</summary>
public sealed class VistasDosFiltros
{
    public bool Plantas { get; set; } = true;

    public bool Elevacoes { get; set; } = true;

    public bool Cortes { get; set; } = true;

    public bool Vistas3D { get; set; } = true;

    [JsonIgnore]
    public bool Alguma => Plantas || Elevacoes || Cortes || Vistas3D;
}
