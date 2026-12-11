using System;
using System.Collections.Generic;
using System.Linq;

namespace JFSForge.Core.Seguranca
{
    /// <summary>Veredito da consolidação das leituras redundantes (Camada 1).</summary>
    public enum EstadoRedundancia
    {
        /// <summary>Nenhum armazém tem registro: é uma instalação nova (semear o estado).</summary>
        InstalacaoNova,

        /// <summary>Há registro coerente: seguir com o <see cref="ResultadoConsolidacao.Consolidado"/>.</summary>
        Ok,

        /// <summary>
        /// Um armazém que PARTICIPAVA (estava no manifesto das cópias presentes) está vazio: alguém apagou ou
        /// editou uma cópia. Indício de adulteração — falha discreta (nunca anunciar "fraude").
        /// </summary>
        Fraude,
    }

    /// <summary>A leitura de um armazém identificado pelo nome estável dele (o mesmo usado no manifesto).</summary>
    public readonly record struct LeituraDeArmazem(string Armazem, LeituraControle Leitura);

    /// <summary>Estado consolidado + o registro resultante (quando há um) + quem faltou (para diagnóstico).</summary>
    public readonly record struct ResultadoConsolidacao(
        EstadoRedundancia Estado,
        RegistroControle? Consolidado,
        IReadOnlyList<string>? Faltando = null);

    /// <summary>
    /// Camada 1 — Redundância (anti-apagar). Lógica pura e testável: dadas as leituras nomeadas dos armazéns,
    /// decide instalação-nova / ok / fraude e produz o registro consolidado.
    ///
    /// Regras:
    /// - Nenhum presente → instalação nova.
    /// - Manifesto esperado = INTERSEÇÃO dos <see cref="RegistroControle.Participantes"/> das cópias presentes que
    ///   têm manifesto (cópias v1, sem manifesto, não opinam). Interseção: se as cópias discordam (uma gravação
    ///   falhou no meio), vale o conjunto em que todas concordam — nunca acusa um armazém por engano nosso.
    /// - Fraude ⇔ algum armazém AUSENTE está no manifesto esperado.
    /// - Ausente fora do manifesto (nunca pôde ser gravado, ex.: HKLM sem admin) → ignorado.
    /// - Sem nenhum manifesto (só cópias v1) → leniente: ausentes ignorados (o chamador regrava em v2).
    /// - <see cref="EstadoLeitura.Inacessivel"/> → sempre ignorado (não dá para concluir nada).
    /// - Consolidação: <b>última data vista = MÁXIMO</b> (âncora anti-atraso), <b>instalado em = MÍNIMO</b>
    ///   (a instalação mais antiga vence, para não reiniciar o período reinstalando).
    /// </summary>
    public static class ConsolidadorDeControle
    {
        public static ResultadoConsolidacao Consolidar(IEnumerable<LeituraDeArmazem> leituras)
        {
            if (leituras is null) throw new ArgumentNullException(nameof(leituras));

            var lista = leituras.ToList();
            var presentes = lista
                .Where(l => l.Leitura.Estado == EstadoLeitura.Presente && l.Leitura.Registro is not null)
                .Select(l => l.Leitura.Registro!)
                .ToList();

            if (presentes.Count == 0)
                return new ResultadoConsolidacao(EstadoRedundancia.InstalacaoNova, null);

            var consolidado = new RegistroControle(
                instaladoEmUtc: presentes.Min(r => r.InstaladoEmUtc),
                ultimaDataVistaUtc: presentes.Max(r => r.UltimaDataVistaUtc));

            var esperados = ManifestoEsperado(presentes);
            if (esperados is null)
                return new ResultadoConsolidacao(EstadoRedundancia.Ok, consolidado);

            var faltando = lista
                .Where(l => l.Leitura.Estado == EstadoLeitura.Ausente && esperados.Contains(l.Armazem))
                .Select(l => l.Armazem)
                .ToList();

            return faltando.Count > 0
                ? new ResultadoConsolidacao(EstadoRedundancia.Fraude, consolidado, faltando)
                : new ResultadoConsolidacao(EstadoRedundancia.Ok, consolidado);
        }

        /// <summary>Interseção dos manifestos das cópias que têm manifesto; <c>null</c> se nenhuma tem.</summary>
        private static HashSet<string>? ManifestoEsperado(IEnumerable<RegistroControle> presentes)
        {
            HashSet<string>? esperados = null;
            foreach (var manifesto in presentes.Select(r => r.Participantes).Where(p => p is not null))
            {
                if (esperados is null)
                    esperados = new HashSet<string>(manifesto!, StringComparer.Ordinal);
                else
                    esperados.IntersectWith(manifesto!);
            }

            return esperados;
        }
    }
}
