using System.Globalization;
using JFSForge.Core.PrimeiraFiada.Configuracao;

namespace JFSForge.Core.PrimeiraFiada.Completar
{
    /// <summary>
    /// O que o usuário fez num card do Completar, gravado no projeto para a próxima vez (docs/completar-variacoes.md):
    /// a pilha de fiadas e o cortar/nascer de cada laje/patamar (pela assinatura, não pelo Id do elemento).
    /// Guarda também a configuração com que foi feito: se ela mudou, a gravação não vale mais.
    /// </summary>
    public sealed class VariacaoGravada
    {
        public List<FiadaDoCard> Fiadas { get; set; } = new();

        /// <summary>Assinatura da interferência → "cortar" | "nascer".</summary>
        public Dictionary<string, string> Modos { get; set; } = new();

        public double AlturaDaFiadaCm { get; set; }
        public double JuntaCm { get; set; }
        public bool ConsiderarBlocoDe11 { get; set; }
    }

    /// <summary>Todas as variações do projeto, pela chave (altura + lajes/patamares).</summary>
    public sealed class DadosDasVariacoes
    {
        public int Versao { get; set; } = 1;
        public Dictionary<string, VariacaoGravada> Variacoes { get; set; } = new();
    }

    /// <summary>
    /// Variação = paredes com a mesma altura e as mesmas lajes/patamares (tipo, base e topo em relação à base da parede,
    /// a 0,1 cm). É a chave com que o Completar grava e recupera o que foi escolhido no card.
    /// </summary>
    public static class VariacaoDoCompletar
    {
        public static string Chave(CardDeAltura card) =>
            $"h={Cm(card.AlturaCm)}" + string.Concat(card.Interferencias.Select(Assinatura).Distinct().OrderBy(a => a, StringComparer.Ordinal).Select(a => "|" + a));

        public static string Assinatura(InterferenciaDoCard interferencia) =>
            $"{interferencia.Tipo}:{Cm(interferencia.BaseCm)}-{Cm(interferencia.TopoCm)}";

        /// <summary>A gravação ainda vale com a configuração de agora (altura da fiada, junta e bloco de 11).</summary>
        public static bool Vale(VariacaoGravada gravada, CardDeAltura card) =>
            gravada.Fiadas.Count > 0
            && Math.Abs(gravada.AlturaDaFiadaCm - card.AlturaDaFiadaCm) < 0.05
            && Math.Abs(gravada.JuntaCm - card.JuntaCm) < 0.05
            && (card.ConsiderarBlocoDe11 || !gravada.Fiadas.Any(f => f.tipo == "bloco11"));

        /// <summary>
        /// O card com a pilha e os modos gravados (e Gravada = true); sem gravação válida, o card como veio. A sugestão do
        /// motor fica em FiadasSugeridas / ModoSugerido, para a janela voltar a ela.
        /// </summary>
        public static CardDeAltura Aplicar(CardDeAltura card, VariacaoGravada? gravada)
        {
            if (gravada == null || !Vale(gravada, card))
                return card;
            return card with
            {
                Gravada = true,
                Fiadas = gravada.Fiadas.Select(f => f with { }).ToList(),
                Interferencias = card.Interferencias
                    .Select(i => gravada.Modos.TryGetValue(Assinatura(i), out var modo) ? i with { Modo = modo } : i)
                    .ToList(),
            };
        }

        /// <param name="modosPorId">Interferência (Id do card) → modo escolhido.</param>
        public static VariacaoGravada Gravar(CardDeAltura card, IEnumerable<FiadaDoCard> fiadas, IReadOnlyDictionary<string, ModoDeInterferencia> modosPorId)
        {
            var modos = new Dictionary<string, string>();
            foreach (var interferencia in card.Interferencias)
                if (modosPorId.TryGetValue(interferencia.Id, out var modo))
                    modos[Assinatura(interferencia)] = modo == ModoDeInterferencia.Nascer ? "nascer" : "cortar";
            return new VariacaoGravada
            {
                Fiadas = fiadas.ToList(),
                Modos = modos,
                AlturaDaFiadaCm = card.AlturaDaFiadaCm,
                JuntaCm = card.JuntaCm,
                ConsiderarBlocoDe11 = card.ConsiderarBlocoDe11,
            };
        }

        private static string Cm(double valor) => Math.Round(valor, 1).ToString("0.0", CultureInfo.InvariantCulture);
    }
}
