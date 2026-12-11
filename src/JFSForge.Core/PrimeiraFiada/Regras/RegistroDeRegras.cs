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
    /// <remarks>
    /// As regras NÃO guardam números: os valores ficam no arquivo de cada linha (tabela de peças, pesos, limites).
    /// <see cref="IRegraDeModulacao.PesoDeFabrica"/> é 1 em todas — serve só de multiplicador para a configuração do usuário.
    /// </remarks>
    public static class RegistroDeRegras
    {
        public static IReadOnlyList<IRegraDeModulacao> Gerais { get; } = new IRegraDeModulacao[]
        {
            // ── Restrições: eliminam o candidato (Regras/Restricoes) ──
            new PecaPermitidaNoLugar(),         // quina e ponta livre, pela tabela (null = proibida)
            new NuncaEncostadaNo54(),           // 9 nunca perpendicular ao 54 do T/cruz (tabela: PodeEncostarNo54Perpendicular)
            new CompensadoresNuncaVizinhos(),   // 4 e 9 nunca lado a lado
            new MedidasDentroDosLimites(),      // folga só na ponta livre, dentro do máximo
            new NaoPassarDoComprimento(),

            // ── Preferências: somam custo, vence o menor (Regras/Preferencias) ──
            new CustoDasPecasNoTrecho(),        // tabela: custo de cada peça no trecho, na quina, na ponta livre
            new PecaNoBatente(),                // tabela: NoBatente (por fora do batente: 39, 34 ou 19; 4 e 9 nunca) — D17
            new AjusteNaJuntaDoBatente(),       // pesos: JuntaAlteradaLongeDoBatente (ajuste na junta ao lado da peça do batente) — D17
            new PecaForaDoMeioDaParede(),       // tabela: ForaDoMeioDaParede (4 e 9 empurrados para o meio)
            new PecaAoLadoDo54(),               // tabela: AoLadoDo54 (evitar 4 e 9 encostados no 54)
            new PecaEncostadaNaQuina(),         // tabela: EncostadaNaQuina (9 na quina do L: raríssimo)
            new BlocosDe34NasPontas(),          // sem aberturas: 34 divididos nas pontas do trecho (4 → 2+2, 3 → 2+1, ponta solta com mais)
            new MenosPecas(),                   // pesos: PorPecaUsada
            new FolgaMinima(),                  // pesos: PorCentimetroDeFolga (só na opção folga na ponta livre)
            new JuntasVariaveis(),              // pesos: PorCentimetroDeJuntaVariavel, JuntaForaDaFaixaIdeal (fora do módulo)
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
