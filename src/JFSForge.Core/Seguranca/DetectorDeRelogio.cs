using System;
using System.Linq;

namespace JFSForge.Core.Seguranca
{
    /// <summary>
    /// Camada 4 — relógio real (anti-atrasar). Parte pura e testável: dado "agora" e as âncoras de tempo, decide
    /// se o relógio foi atrasado. Tudo em UTC (fuso e horário de verão não interferem).
    ///
    /// Duas fontes, cada uma com a sua folga (ver <see cref="ParametrosDeRelogio"/>):
    /// - a ÂNCORA (última data vista que o plugin gravou, selada) — confiável, folga pequena;
    /// - o PISO DO SISTEMA (datas de arquivos) — não autenticado, folga grande, só pega atraso grosseiro.
    /// O piso do sistema só serve para DETECTAR — nunca é persistido como nova "última vista".
    /// </summary>
    public static class DetectorDeRelogio
    {
        /// <summary>Folga padrão do overload simples (uma fonte só).</summary>
        public static readonly TimeSpan ToleranciaPadrao = TimeSpan.FromMinutes(5);

        /// <summary>Maior âncora não-nula (o piso), ou <c>null</c> se não houver nenhuma.</summary>
        public static DateTime? Piso(params DateTime?[] ancoras)
        {
            var presentes = (ancoras ?? Array.Empty<DateTime?>())
                .Where(a => a.HasValue)
                .Select(a => a!.Value)
                .ToList();
            return presentes.Count == 0 ? null : presentes.Max();
        }

        /// <summary><c>true</c> quando "agora" está antes do piso além da tolerância (relógio atrasado).</summary>
        public static bool RelogioAtrasado(DateTime agoraUtc, DateTime? piso, TimeSpan? tolerancia = null)
        {
            if (piso is null)
                return false;

            var tol = tolerancia ?? ToleranciaPadrao;
            return agoraUtc < piso.Value - tol;
        }

        /// <summary>
        /// Relógio atrasado em relação à âncora confiável (com <see cref="ParametrosDeRelogio.ToleranciaAncora"/>)
        /// OU ao piso do sistema (com <see cref="ParametrosDeRelogio.ToleranciaPisoSistema"/>).
        /// </summary>
        public static bool RelogioAtrasado(DateTime agoraUtc, DateTime? ancora, DateTime? pisoSistema, ParametrosDeRelogio parametros)
        {
            if (parametros is null) throw new ArgumentNullException(nameof(parametros));

            return RelogioAtrasado(agoraUtc, ancora, parametros.ToleranciaAncora)
                   || RelogioAtrasado(agoraUtc, pisoSistema, parametros.ToleranciaPisoSistema);
        }

        /// <summary>
        /// Uma data de arquivo vale como piso? Não, se estiver mais no futuro que
        /// <see cref="ParametrosDeRelogio.TetoFuturo"/> (arquivo corrompido/mal datado).
        /// </summary>
        public static bool DataUtilParaPiso(DateTime dataUtc, DateTime agoraUtc, ParametrosDeRelogio parametros)
        {
            if (parametros is null) throw new ArgumentNullException(nameof(parametros));
            return dataUtc <= agoraUtc + parametros.TetoFuturo;
        }
    }
}
