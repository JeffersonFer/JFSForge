using JFSForge.Core.PrimeiraFiada.Configuracao;

namespace JFSForge.Core.PrimeiraFiada.Regras.Amarracao
{
    /// <summary>
    /// Regra que avalia a amarração entre duas fiadas sobrepostas (D13). É sempre uma preferência: às vezes não há como
    /// evitar uma junta a prumo, então ela custa muito, mas a solução não é descartada.
    /// Os pesos e as distâncias ficam na linha (<see cref="Linhas.PesosDaLinha"/>); <see cref="PesoDeFabrica"/> é só o
    /// multiplicador da configuração (1).
    /// </summary>
    public interface IRegraDeAmarracao
    {
        /// <summary>Identificador estável, gravado nas configurações. Não mudar depois de publicado.</summary>
        string Id { get; }

        string Nome { get; }

        string Descricao { get; }

        double PesoDeFabrica { get; }

        ResultadoDeRegra Avaliar(ContextoDeAmarracao contexto);
    }

    /// <summary>Lista das regras de amarração. Para acrescentar: criar a classe e incluir uma linha em <see cref="Todas"/>.</summary>
    public static class RegistroDeRegrasDeAmarracao
    {
        public static IReadOnlyList<IRegraDeAmarracao> Todas { get; } = new IRegraDeAmarracao[]
        {
            new JuntaAPrumo(),                  // pesos: JuntaAPrumo, JuntaAPrumoAteCm
            new AmarracaoFraca(),               // pesos: AmarracaoFraca, AmarracaoFracaAteCm
            new AmarracaoMenorQueMeioBloco(),   // pesos: AmarracaoMenorQueMeioBloco
        };

        /// <summary>Regras ligadas na configuração, com o multiplicador efetivo.</summary>
        public static IReadOnlyList<(IRegraDeAmarracao regra, double multiplicador)> Ativas(ConfiguracaoPrimeiraFiada configuracao)
        {
            var ativas = new List<(IRegraDeAmarracao, double)>();

            foreach (var regra in Todas)
            {
                var ajuste = configuracao.Regras.TryGetValue(regra.Id, out var ajusteGravado) ? ajusteGravado : null;
                if (ajuste != null && !ajuste.Ligada)
                    continue;

                ativas.Add((regra, regra.PesoDeFabrica * (ajuste?.Peso ?? 1.0)));
            }

            return ativas;
        }

        /// <summary>Custo total de amarração entre duas fiadas, com os motivos.</summary>
        public static (double custo, IReadOnlyList<string> motivos) Avaliar(ContextoDeAmarracao contexto)
        {
            var custoTotal = 0.0;
            var motivos = new List<string>();

            foreach (var (regra, multiplicador) in Ativas(contexto.Configuracao))
            {
                var resultado = regra.Avaliar(contexto);
                if (resultado.Custo <= 0)
                    continue;

                custoTotal += resultado.Custo * multiplicador;
                if (resultado.Motivo != null)
                    motivos.Add(resultado.Motivo);
            }

            return (custoTotal, motivos);
        }
    }
}
