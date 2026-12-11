using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace JFSForge.Core.Seguranca
{
    /// <summary>
    /// Estado de controle de expiração guardado (de forma redundante) nos armazéns da Camada 1.
    /// Todas as datas são em UTC (Camada 4: comparar relógio sempre em UTC).
    /// A serialização é texto puro nesta camada; a Camada 2 (DPAPI + HMAC) cifra e sela por cima deste
    /// formato, sem mudar o modelo — então o manifesto de <see cref="Participantes"/> fica protegido pelo selo.
    /// </summary>
    public sealed record RegistroControle
    {
        /// <summary>Formato atual: <c>v2|{instalado:o}|{ultimaVista:o}|{participantes separados por vírgula}</c>.</summary>
        public const string Versao = "v2";

        /// <summary>Formato antigo, ainda lido: <c>v1|{instalado:o}|{ultimaVista:o}</c> (sem manifesto).</summary>
        public const string VersaoLegada = "v1";

        private const char SeparadorParticipantes = ',';

        public RegistroControle(DateTime instaladoEmUtc, DateTime ultimaDataVistaUtc, IEnumerable<string>? participantes = null)
        {
            InstaladoEmUtc = ParaUtc(instaladoEmUtc);
            UltimaDataVistaUtc = ParaUtc(ultimaDataVistaUtc);
            Participantes = participantes is null ? null : Normalizar(participantes);
        }

        /// <summary>Quando esta instalação foi vista pela primeira vez (seed da instalação nova).</summary>
        public DateTime InstaladoEmUtc { get; }

        /// <summary>Data/hora mais recente em que o plugin rodou (âncora anti-atraso de relógio).</summary>
        public DateTime UltimaDataVistaUtc { get; }

        /// <summary>
        /// Manifesto: os armazéns em que este registro foi gravado com sucesso. É o que permite distinguir
        /// "cópia apagada" (estava no manifesto e sumiu) de "armazém que nunca pôde ser gravado" (ex.: HKLM sem
        /// admin). <c>null</c> = desconhecido (registro no formato antigo v1).
        /// </summary>
        public IReadOnlyCollection<string>? Participantes { get; }

        /// <summary>Mesmo registro com outro manifesto de participantes.</summary>
        public RegistroControle ComParticipantes(IEnumerable<string> participantes) =>
            new(InstaladoEmUtc, UltimaDataVistaUtc, participantes ?? throw new ArgumentNullException(nameof(participantes)));

        /// <summary>Serializa em uma linha: v2 quando há manifesto, v1 quando não há (ida-e-volta exata).</summary>
        public string Serializar()
        {
            var instalado = InstaladoEmUtc.ToString("o", CultureInfo.InvariantCulture);
            var vista = UltimaDataVistaUtc.ToString("o", CultureInfo.InvariantCulture);

            return Participantes is null
                ? string.Join("|", VersaoLegada, instalado, vista)
                : string.Join("|", Versao, instalado, vista, string.Join(SeparadorParticipantes.ToString(), Participantes));
        }

        /// <summary>
        /// Lê o formato serializado (v2 ou v1). Retorna <c>null</c> quando o texto está ausente ou não é
        /// reconhecível — quem chama decide o que fazer com isso (ver <see cref="ConsolidadorDeControle"/>).
        /// </summary>
        public static RegistroControle? TentarDesserializar(string? conteudo)
        {
            if (string.IsNullOrWhiteSpace(conteudo))
                return null;

            var partes = conteudo!.Trim().Split('|');

            if (partes[0] == Versao && partes.Length == 4)
            {
                if (!TentarData(partes[1], out var instalado) || !TentarData(partes[2], out var ultima))
                    return null;

                var participantes = partes[3].Split(new[] { SeparadorParticipantes }, StringSplitOptions.RemoveEmptyEntries);
                return new RegistroControle(instalado, ultima, participantes);
            }

            if (partes[0] == VersaoLegada && partes.Length >= 3)
            {
                if (!TentarData(partes[1], out var instalado) || !TentarData(partes[2], out var ultima))
                    return null;

                return new RegistroControle(instalado, ultima);
            }

            return null;
        }

        public bool Equals(RegistroControle? outro)
        {
            if (outro is null) return false;
            if (ReferenceEquals(this, outro)) return true;

            return InstaladoEmUtc == outro.InstaladoEmUtc
                   && UltimaDataVistaUtc == outro.UltimaDataVistaUtc
                   && MesmosParticipantes(Participantes, outro.Participantes);
        }

        public override int GetHashCode() =>
            HashCode.Combine(InstaladoEmUtc, UltimaDataVistaUtc, Participantes?.Count ?? -1);

        private static bool MesmosParticipantes(IReadOnlyCollection<string>? a, IReadOnlyCollection<string>? b)
        {
            if (a is null || b is null) return a is null && b is null;
            return a.Count == b.Count && a.All(b.Contains);
        }

        private static IReadOnlyCollection<string> Normalizar(IEnumerable<string> participantes)
        {
            var lista = new List<string>();
            foreach (var bruto in participantes)
            {
                var nome = bruto?.Trim();
                if (string.IsNullOrEmpty(nome))
                    continue;
                if (nome!.IndexOf('|') >= 0 || nome.IndexOf(SeparadorParticipantes) >= 0)
                    throw new ArgumentException($"Nome de armazém inválido: '{nome}'.", nameof(participantes));
                if (!lista.Contains(nome, StringComparer.Ordinal))
                    lista.Add(nome);
            }

            lista.Sort(StringComparer.Ordinal);
            return lista.AsReadOnly();
        }

        private static bool TentarData(string texto, out DateTime data) =>
            DateTime.TryParse(texto, CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out data);

        private static DateTime ParaUtc(DateTime d) => d.Kind switch
        {
            DateTimeKind.Utc => d,
            DateTimeKind.Local => d.ToUniversalTime(),
            _ => DateTime.SpecifyKind(d, DateTimeKind.Utc),
        };
    }
}
