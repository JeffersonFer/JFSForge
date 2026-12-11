using System;
using System.Globalization;

namespace JFSForge.Core.Seguranca
{
    /// <summary>
    /// Camada 5 — licença offline assinada. Amarra um teto de validade a uma máquina (impressão da
    /// Camada 3). O conteúdo canônico é o que é assinado; o <c>.lic</c> guarda assinatura + canônico.
    ///
    /// Canônico (ordem fixa): <c>v1|{impressao}|{validade:o}|{emitida:o}|{cliente}</c>.
    /// Só o <c>cliente</c> é livre e vai no fim (pode conter '|'); os demais campos não têm '|'.
    /// Datas em UTC.
    /// </summary>
    public sealed record Licenca
    {
        public const string Versao = "v1";

        public Licenca(string impressaoMaquina, DateTime validadeUtc, DateTime emitidaEmUtc, string cliente = "")
        {
            ImpressaoMaquina = impressaoMaquina ?? string.Empty;
            ValidadeUtc = ParaUtc(validadeUtc);
            EmitidaEmUtc = ParaUtc(emitidaEmUtc);
            Cliente = cliente ?? string.Empty;
        }

        public string ImpressaoMaquina { get; }
        public DateTime ValidadeUtc { get; }
        public DateTime EmitidaEmUtc { get; }
        public string Cliente { get; }

        public string ParaCanonico() =>
            string.Join("|", Versao,
                ImpressaoMaquina,
                ValidadeUtc.ToString("o", CultureInfo.InvariantCulture),
                EmitidaEmUtc.ToString("o", CultureInfo.InvariantCulture),
                Cliente);

        public static Licenca? TentarDoCanonico(string? canonico)
        {
            if (string.IsNullOrWhiteSpace(canonico))
                return null;

            // 5 campos; o 5º (cliente) absorve o resto, mesmo com '|'.
            var partes = canonico.Split('|', 5);
            if (partes.Length < 5 || partes[0] != Versao)
                return null;

            if (!TentarData(partes[2], out var validade) || !TentarData(partes[3], out var emitida))
                return null;

            return new Licenca(partes[1], validade, emitida, partes[4]);
        }

        private static bool TentarData(string texto, out DateTime data) =>
            DateTime.TryParse(texto, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out data);

        private static DateTime ParaUtc(DateTime d) => d.Kind switch
        {
            DateTimeKind.Utc => d,
            DateTimeKind.Local => d.ToUniversalTime(),
            _ => DateTime.SpecifyKind(d, DateTimeKind.Utc),
        };
    }
}
