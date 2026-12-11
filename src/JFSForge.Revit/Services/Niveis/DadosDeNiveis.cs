using JFSForge.Core.Niveis;

namespace JFSForge.Revit.Services.Niveis
{
    /// <summary>O que a ferramenta de níveis guarda no projeto (<see cref="RepositorioDeNiveis"/>).</summary>
    internal sealed class DadosDeNiveis
    {
        public ConfiguracaoDeNiveis Configuracao { get; set; } = new();

        /// <summary>Id da vista → ids das cotas de nível criadas nela (apagadas ao cotar de novo a mesma vista).</summary>
        public Dictionary<string, List<long>> CotasPorVista { get; set; } = new();

        /// <summary>A legenda em que a ferramenta desenha e o que ela pôs lá (só isso é apagado ao refazer).</summary>
        public LegendaDesenhada Legenda { get; set; } = new();
    }

    internal sealed class LegendaDesenhada
    {
        /// <summary>UniqueId da vista: acha a legenda mesmo que alguém a renomeie no projeto.</summary>
        public string? IdUnicoDaVista { get; set; }

        /// <summary>O nome configurado quando a vista foi achada: se o usuário trocar o nome na janela, procura de novo pelo nome.</summary>
        public string? NomeConfigurado { get; set; }

        /// <summary>Ids dos textos e regiões que a ferramenta desenhou na legenda.</summary>
        public List<long> Ids { get; set; } = new();
    }
}
