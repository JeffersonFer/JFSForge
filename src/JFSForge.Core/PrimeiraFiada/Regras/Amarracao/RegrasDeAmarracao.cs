using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Linhas;

namespace JFSForge.Core.PrimeiraFiada.Regras.Amarracao
{
    /// <summary>Tudo o que uma regra de amarração pode consultar: as juntas de duas fiadas sobrepostas numa mesma linha.</summary>
    public sealed class ContextoDeAmarracao
    {
        public LinhaDeBlocos Blocos { get; }

        /// <summary>Posição do centro de cada junta da fiada de baixo, na coordenada da linha (cm).</summary>
        public IReadOnlyList<double> JuntasDaFiadaDeBaixo { get; }

        /// <summary>Posição do centro de cada junta da fiada de cima, na coordenada da linha (cm).</summary>
        public IReadOnlyList<double> JuntasDaFiadaDeCima { get; }

        public ConfiguracaoPrimeiraFiada Configuracao { get; }

        public ContextoDeAmarracao(LinhaDeBlocos blocos, IReadOnlyList<double> juntasDaFiadaDeBaixo,
                                   IReadOnlyList<double> juntasDaFiadaDeCima, ConfiguracaoPrimeiraFiada configuracao)
        {
            Blocos = blocos;
            JuntasDaFiadaDeBaixo = juntasDaFiadaDeBaixo;
            JuntasDaFiadaDeCima = juntasDaFiadaDeCima;
            Configuracao = configuracao;
        }

        /// <summary>Para cada junta de cima, a distância até a junta de baixo mais próxima (infinito se não houver juntas embaixo).</summary>
        public IEnumerable<double> SobreposicoesDasJuntasDeCima()
        {
            foreach (var juntaDeCima in JuntasDaFiadaDeCima)
            {
                yield return JuntasDaFiadaDeBaixo.Count == 0
                    ? double.PositiveInfinity
                    : JuntasDaFiadaDeBaixo.Min(juntaDeBaixo => Math.Abs(juntaDeBaixo - juntaDeCima));
            }
        }
    }

    /// <summary>
    /// Regra que avalia a amarração entre duas fiadas sobrepostas (regras 12 e 13 do D13). É sempre uma preferência:
    /// às vezes não há como evitar uma junta a prumo, então ela custa muito, mas a solução não é descartada.
    /// Liga/desliga e peso pela mesma configuração das regras de modulação (<see cref="ConfiguracaoPrimeiraFiada.Regras"/>).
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

    /// <summary>Regra 12 — junta a prumo: junta de cima a menos de 3 cm de uma junta de baixo.</summary>
    public sealed class JuntaAPrumo : IRegraDeAmarracao
    {
        public const double DistanciaMaximaCm = 3.0;

        public string Id => "junta-a-prumo";
        public string Nome => "Junta a prumo";
        public string Descricao => "Junta da fiada de cima a menos de 3 cm de uma junta da fiada de baixo (junta vertical contínua).";
        public double PesoDeFabrica => 10000;

        public ResultadoDeRegra Avaliar(ContextoDeAmarracao contexto)
        {
            var quantidade = contexto.SobreposicoesDasJuntasDeCima().Count(distancia => distancia < DistanciaMaximaCm);
            return ResultadoDeRegra.Custar(quantidade, quantidade > 0 ? $"{quantidade} junta(s) a prumo" : null);
        }
    }

    /// <summary>Regra 13a — amarração fraca: o bloco de cima apoia pouco no de baixo (3 a 15 cm entre juntas).</summary>
    public sealed class AmarracaoFraca : IRegraDeAmarracao
    {
        public const double DistanciaMaximaCm = 15.0;

        public string Id => "amarracao-fraca";
        public string Nome => "Amarração fraca";
        public string Descricao => "Junta da fiada de cima entre 3 e 15 cm de uma junta da fiada de baixo.";
        public double PesoDeFabrica => 50;

        public ResultadoDeRegra Avaliar(ContextoDeAmarracao contexto)
        {
            var quantidade = contexto.SobreposicoesDasJuntasDeCima()
                .Count(distancia => distancia >= JuntaAPrumo.DistanciaMaximaCm && distancia < DistanciaMaximaCm);

            return ResultadoDeRegra.Custar(quantidade, quantidade > 0 ? $"{quantidade} junta(s) com amarração fraca" : null);
        }
    }

    /// <summary>Regra 13b — amarração menor que meio bloco: entre 15 cm e meio módulo (ex.: 19,5 cm na linha de módulo 40).</summary>
    public sealed class AmarracaoMenorQueMeioBloco : IRegraDeAmarracao
    {
        public string Id => "amarracao-menor-que-meio-bloco";
        public string Nome => "Amarração menor que meio bloco";
        public string Descricao => "Junta da fiada de cima entre 15 cm e meio módulo (menos 0,5 cm) de uma junta da fiada de baixo.";
        public double PesoDeFabrica => 5;

        public ResultadoDeRegra Avaliar(ContextoDeAmarracao contexto)
        {
            var meioModuloMenosTolerancia = contexto.Blocos.ModuloCm / 2.0 - 0.5;
            var quantidade = contexto.SobreposicoesDasJuntasDeCima()
                .Count(distancia => distancia >= AmarracaoFraca.DistanciaMaximaCm && distancia < meioModuloMenosTolerancia);

            return ResultadoDeRegra.Custar(quantidade, quantidade > 0 ? $"{quantidade} junta(s) com amarração menor que meio bloco" : null);
        }
    }

    /// <summary>Lista das regras de amarração. Para acrescentar: criar a classe e incluir uma linha em <see cref="Todas"/>.</summary>
    public static class RegistroDeRegrasDeAmarracao
    {
        public static IReadOnlyList<IRegraDeAmarracao> Todas { get; } = new IRegraDeAmarracao[]
        {
            new JuntaAPrumo(),
            new AmarracaoFraca(),
            new AmarracaoMenorQueMeioBloco(),
        };

        /// <summary>Regras ligadas na configuração, com o peso efetivo (fábrica × multiplicador).</summary>
        public static IReadOnlyList<(IRegraDeAmarracao regra, double peso)> Ativas(ConfiguracaoPrimeiraFiada configuracao)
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

        /// <summary>Custo total de amarração entre duas fiadas, com as parcelas por regra.</summary>
        public static (double custo, IReadOnlyList<string> motivos) Avaliar(ContextoDeAmarracao contexto)
        {
            var custoTotal = 0.0;
            var motivos = new List<string>();

            foreach (var (regra, peso) in Ativas(contexto.Configuracao))
            {
                var resultado = regra.Avaliar(contexto);
                if (resultado.Custo <= 0)
                    continue;

                custoTotal += resultado.Custo * peso;
                if (resultado.Motivo != null)
                    motivos.Add(resultado.Motivo);
            }

            return (custoTotal, motivos);
        }
    }
}
