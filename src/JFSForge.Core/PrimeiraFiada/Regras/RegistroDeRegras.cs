using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Regras.Preferencias;
using JFSForge.Core.PrimeiraFiada.Regras.Restricoes;

namespace JFSForge.Core.PrimeiraFiada.Regras
{
    /// <summary>Uma regra pronta para uso, já com o peso efetivo da configuração.</summary>
    public sealed class RegraAtiva
    {
        public IRegraDeModulacao Regra { get; }

        /// <summary>Peso de fábrica × multiplicador da configuração.</summary>
        public double Peso { get; }

        public RegraAtiva(IRegraDeModulacao regra, double peso)
        {
            Regra = regra;
            Peso = peso;
        }
    }

    /// <summary>
    /// Lista das regras gerais de modulação (D10). Para acrescentar uma regra: criar a classe e incluir uma linha em <see cref="Gerais"/>.
    /// Para retirar: apagar a linha. Regras próprias de uma linha de blocos ficam na própria linha (<see cref="LinhaDeBlocos.RegrasProprias"/>).
    /// </summary>
    public static class RegistroDeRegras
    {
        public static IReadOnlyList<IRegraDeModulacao> Gerais { get; } = new IRegraDeModulacao[]
        {
            // Restrições (eliminam o candidato) — Regras/Restricoes
            new PecaPermitidaNoLugar(),    // quina e ponta livre, pela tabela da linha
            new NuncaEncostadaNo54(),      // 9 nunca perpendicular ao 54
            new MedidasDentroDosLimites(),
            new NaoPassarDoComprimento(),
            new CompensadoresSeparados(),  // 4 e 9 nunca lado a lado

            // Preferências (somam custo) — Regras/Preferencias
            new CustoDasPecasNoTrecho(),   // tabela de custo das peças, no arquivo de cada linha
            new MenosPecas(),
            new CompensadorNoMeioDaParede(),           // 4 e 9 empurrados para o meio (o 4 pode ficar na amarração do L)
            new CompensadorAoLadoDoCinquentaEQuatro(),  // evitar ao máximo 4 ou 9 encostado no 54
            new PecaEncostadaNaQuina(),                 // 9 encostado na quina do L: raríssimo (coluna da tabela)
            new FolgaMinima(),
        };

        /// <summary>Todas as regras que valem para a linha (gerais não desligadas pela linha + próprias), antes da configuração.</summary>
        public static IReadOnlyList<IRegraDeModulacao> DaLinha(LinhaDeBlocos linha)
            => Gerais
                .Where(regra => !linha.RegrasGeraisDesligadas.Contains(regra.Id))
                .Concat(linha.RegrasProprias)
                .ToList();

        /// <summary>Regras da linha ligadas na configuração, com o peso efetivo.</summary>
        public static IReadOnlyList<RegraAtiva> Ativas(LinhaDeBlocos linha, ConfiguracaoPrimeiraFiada configuracao)
        {
            var ativas = new List<RegraAtiva>();

            foreach (var regra in DaLinha(linha))
            {
                var ajuste = configuracao.Regras.TryGetValue(regra.Id, out var ajusteGravado) ? ajusteGravado : null;

                if (ajuste != null && !ajuste.Ligada)
                    continue;

                ativas.Add(new RegraAtiva(regra, regra.PesoDeFabrica * (ajuste?.Peso ?? 1.0)));
            }

            return ativas;
        }

        /// <summary>Todas as regras conhecidas (gerais e próprias de todas as linhas), para a janela de configurações.</summary>
        public static IReadOnlyList<IRegraDeModulacao> Todas()
            => Gerais
                .Concat(RegistroDeLinhas.Todas.SelectMany(linha => linha.RegrasProprias))
                .GroupBy(regra => regra.Id)
                .Select(grupo => grupo.First())
                .ToList();
    }
}
