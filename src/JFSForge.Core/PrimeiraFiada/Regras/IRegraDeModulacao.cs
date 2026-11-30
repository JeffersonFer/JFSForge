using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Core.PrimeiraFiada.Regras
{
    public enum TipoDeRegra
    {
        /// <summary>Eliminatória: se violada, o candidato é descartado.</summary>
        Restricao,

        /// <summary>Pontuação: soma custo × peso; vence o candidato de menor custo total.</summary>
        Preferencia
    }

    /// <summary>Resultado de uma regra para um candidato.</summary>
    public readonly struct ResultadoDeRegra
    {
        /// <summary>Restrição violada: o candidato deve ser descartado.</summary>
        public bool Elimina { get; }

        /// <summary>Custo bruto da preferência (antes do peso). Zero = sem penalidade.</summary>
        public double Custo { get; }

        /// <summary>Explicação curta, para o relatório. Null quando não há nada a dizer.</summary>
        public string? Motivo { get; }

        private ResultadoDeRegra(bool elimina, double custo, string? motivo)
        {
            Elimina = elimina;
            Custo = custo;
            Motivo = motivo;
        }

        public static ResultadoDeRegra Ok { get; } = new(false, 0, null);

        public static ResultadoDeRegra Eliminar(string motivo) => new(true, 0, motivo);

        public static ResultadoDeRegra Custar(double custo, string? motivo = null)
            => custo <= 0 ? Ok : new ResultadoDeRegra(false, custo, motivo);
    }

    /// <summary>Tudo o que uma regra pode consultar ao avaliar um candidato.</summary>
    public sealed class ContextoDeAvaliacao
    {
        public SegmentoDeModulacao Segmento { get; }
        public ConfiguracaoPrimeiraFiada Configuracao { get; }

        public ContextoDeAvaliacao(SegmentoDeModulacao segmento, ConfiguracaoPrimeiraFiada configuracao)
        {
            Segmento = segmento;
            Configuracao = configuracao;
        }
    }

    /// <summary>
    /// Uma regra de modulação (D10). Para criar uma: uma classe pequena em Regras/Restricoes ou Regras/Preferencias (ou junto da linha, se for própria dela)
    /// e uma linha em <see cref="RegistroDeRegras"/> (ou nas regras próprias da linha).
    /// </summary>
    public interface IRegraDeModulacao
    {
        /// <summary>Identificador estável, gravado nas configurações. Não mudar depois de publicado.</summary>
        string Id { get; }

        string Nome { get; }

        string Descricao { get; }

        TipoDeRegra Tipo { get; }

        /// <summary>Peso de fábrica (preferências). O peso da configuração multiplica este valor.</summary>
        double PesoDeFabrica { get; }

        ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto);
    }
}
