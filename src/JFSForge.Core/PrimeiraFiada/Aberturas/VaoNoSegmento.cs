using JFSForge.Core.PrimeiraFiada.Nos;

namespace JFSForge.Core.PrimeiraFiada.Aberturas
{
    /// <summary>
    /// Uma abertura vista por um segmento de modulação (D17): batentes medidos a partir do início do segmento (podem cair
    /// fora dele quando o vão passa da ponta) e alturas a partir da base da parede.
    /// </summary>
    public sealed class VaoNoSegmento
    {
        public string AberturaId { get; }
        public TipoDeAbertura Tipo { get; }

        /// <summary>Batente do lado do início do segmento (cm a partir do início do segmento).</summary>
        public double InicioCm { get; }

        /// <summary>Batente do lado do fim do segmento (cm a partir do início do segmento).</summary>
        public double FimCm { get; }

        public double BaseCm { get; }
        public double TopoCm { get; }

        /// <summary>O vão atravessa a altura desta fiada: as peças inteiras dentro dele somem no recorte.</summary>
        public bool CortaAFiada { get; }

        /// <summary>
        /// Compensadores devem ir para dentro deste vão (D17): quando ele corta a fiada, ou numa janela com a opção
        /// "compensadores sob janelas" ligada.
        /// </summary>
        public bool PuxaCompensadores { get; }

        public VaoNoSegmento(string aberturaId, TipoDeAbertura tipo, double inicioCm, double fimCm, double baseCm, double topoCm,
                             bool cortaAFiada = false, bool puxaCompensadores = false)
        {
            CortaAFiada = cortaAFiada;
            PuxaCompensadores = puxaCompensadores || cortaAFiada;
            AberturaId = aberturaId;
            Tipo = tipo;
            InicioCm = inicioCm;
            FimCm = fimCm;
            BaseCm = baseCm;
            TopoCm = topoCm;
        }

        public double LarguraCm => FimCm - InicioCm;

        /// <summary>O vão atravessa a faixa de altura (ex.: a da fiada): as peças dentro dele somem no recorte.</summary>
        public bool CortaAFaixa(double deCm, double ateCm) => BaseCm < ateCm && TopoCm > deCm;

        /// <summary>
        /// O trecho [início, fim] (cm no segmento; ex.: uma junta) some no recorte: fica dentro do vão ou no próprio batente
        /// (até uma junta para fora) e o vão corta esta fiada. Juntas assim não contam na amarração, não custam e não pintam.
        /// </summary>
        public bool SomeNoRecorte(double inicioCm, double fimCm, double junta)
            => CortaAFiada && inicioCm >= InicioCm - junta && fimCm <= FimCm + junta;

        /// <summary>Chave curta para o cache da modulação.</summary>
        public string Chave => $"{Tipo}:{InicioCm:F2}-{FimCm:F2}/{BaseCm:F1}-{TopoCm:F1}/{CortaAFiada}{PuxaCompensadores}";

        public override string ToString() => $"{Tipo} {AberturaId} [{InicioCm:0.#}–{FimCm:0.#}]";
    }

    /// <summary>Leva as aberturas das paredes para a coordenada de uma linha de modulação e de seus segmentos.</summary>
    public static class AberturasDaLinha
    {
        /// <summary>Abertura com os batentes na coordenada da linha (em ordem crescente).</summary>
        public readonly record struct AberturaNaLinha(AberturaNaParede Abertura, double InicioNaLinhaCm, double FimNaLinhaCm);

        /// <summary>
        /// Aberturas das paredes da linha, na coordenada da linha. Cada abertura entra pela parte (trecho da parede) que a
        /// contém; a parte invertida espelha os batentes.
        /// </summary>
        public static IReadOnlyList<AberturaNaLinha> Posicionar(LinhaDeModulacao linha, IReadOnlyDictionary<string, EixoDeParede> paredes)
        {
            var resultado = new List<AberturaNaLinha>();

            foreach (var parte in linha.Partes)
            {
                if (!paredes.TryGetValue(parte.ParedeId, out var eixo))
                    continue;

                var trecho = parte.Trecho;
                foreach (var abertura in eixo.Aberturas)
                {
                    // A abertura pertence ao trecho que contém o centro dela.
                    var centro = (abertura.InicioCm + abertura.FimCm) / 2;
                    if (centro < trecho.InicioCm || centro > trecho.FimCm)
                        continue;

                    var (inicio, fim) = parte.Invertido
                        ? (parte.InicioNaLinhaCm + (trecho.FimCm - abertura.FimCm), parte.InicioNaLinhaCm + (trecho.FimCm - abertura.InicioCm))
                        : (parte.InicioNaLinhaCm + (abertura.InicioCm - trecho.InicioCm), parte.InicioNaLinhaCm + (abertura.FimCm - trecho.InicioCm));

                    resultado.Add(new AberturaNaLinha(abertura, inicio, fim));
                }
            }

            return resultado.OrderBy(abertura => abertura.InicioNaLinhaCm).ToList();
        }

        /// <summary>
        /// Vãos que tocam o segmento [inicioNaLinha, fimNaLinha], medidos a partir do início dele. A faixa da fiada (altura a
        /// partir da base da parede) decide se o vão corta esta fiada.
        /// </summary>
        public static IReadOnlyList<VaoNoSegmento> NoSegmento(IReadOnlyList<AberturaNaLinha> aberturas, double inicioNaLinhaCm, double fimNaLinhaCm,
                                                             double baseDaFiadaCm, double topoDaFiadaCm, bool compensadoresSobJanelas)
            => aberturas
                .Where(abertura => abertura.FimNaLinhaCm > inicioNaLinhaCm && abertura.InicioNaLinhaCm < fimNaLinhaCm)
                .Select(abertura => new VaoNoSegmento(abertura.Abertura.Id, abertura.Abertura.Tipo,
                                                      abertura.InicioNaLinhaCm - inicioNaLinhaCm, abertura.FimNaLinhaCm - inicioNaLinhaCm,
                                                      abertura.Abertura.BaseCm, abertura.Abertura.TopoCm,
                                                      cortaAFiada: abertura.Abertura.CortaAFaixa(baseDaFiadaCm, topoDaFiadaCm),
                                                      puxaCompensadores: compensadoresSobJanelas && abertura.Abertura.Tipo == TipoDeAbertura.Janela))
                .ToList();
    }
}
