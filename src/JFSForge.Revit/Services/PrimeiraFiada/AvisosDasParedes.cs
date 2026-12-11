using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Revit.Services.Agrupador;
using JFSForge.Revit.Services.Elevacoes;
using JFSForge.UI.Windows.Colmeia;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>
    /// Por que a parede está na colmeia: o autocompletar a pulou, ou o aço dela foi limpo porque as fiadas mudaram.
    /// </summary>
    internal enum TipoDeAviso { Completar, Armar }

    /// <summary>Parede sinalizada, já com o que a colmeia precisa (nome e vista da elevação).</summary>
    internal sealed record AvisoDeParede(long ParedeId, TipoDeAviso Tipo, string Nome, ElementId? Elevacao, string Motivo)
    {
        public string IdDaCelula => $"{Agrupador.CelulasDeAviso.Prefixo}{Tipo.ToString().ToLowerInvariant()}-{ParedeId}";

        public CelulaDeEdicao Celula() => new(
            IdDaCelula,
            Tipo == TipoDeAviso.Completar ? "Completar" : "Armar",
            Nome,
            Tipo == TipoDeAviso.Completar ? "Não autocompletou" : "Aço limpo",
            Motivo, DominioDaEdicao.Alerta, "avisos-das-paredes",
            Rodape: Elevacao == null ? $"{Nome} · sem elevação" : $"{Nome} · duplo clique abre a elevação");
    }

    /// <summary>
    /// Avisos das paredes, por projeto (docs/autocompletar.md, docs/aco-no-agrupador.md). Cada parede fica sinalizada na
    /// colmeia até a pendência sumir: completada (à mão ou por outro autocompletar) ou armada de novo. O OK/Cancelar da
    /// rodada não apaga. Quem mostra: o editor de grupos, se estiver aberto; senão, a colmeia só de avisos
    /// (<see cref="QuadroDeAvisos"/>), que abre mesmo com o agrupador desligado. Só memória: fechar o projeto esquece.
    /// </summary>
    internal static class AvisosDasParedes
    {
        private static readonly List<(Document Documento, Dictionary<(long, TipoDeAviso), AvisoDeParede> Avisos)> PorDocumento = new();

        /// <summary>A lista do projeto mudou: quem mostra a colmeia sincroniza as células.</summary>
        public static event Action<Document>? Mudou;

        public static IReadOnlyList<AvisoDeParede> Do(Document documento) =>
            Lista(documento, criar: false)?.Values.ToList() ?? new List<AvisoDeParede>();

        /// <summary>Depois de um autocompletar: tira o aviso das completadas, sinaliza as puladas e mostra a colmeia.</summary>
        public static void Registrar(UIApplication aplicacao, Document documento, ResultadoDoAutocompletar? resultado)
        {
            if (resultado == null || resultado.Vazio)
                return;
            Resolver(documento, resultado.Completadas, TipoDeAviso.Completar, avisar: false);
            Sinalizar(aplicacao, documento, TipoDeAviso.Completar, resultado.Puladas.Select(p => (p.Parede, p.Motivo)));
            Mudou?.Invoke(documento);
        }

        /// <summary>Sinaliza paredes (o motivo vai no balão) e mostra a colmeia de avisos se o editor não estiver aberto.</summary>
        public static void Sinalizar(UIApplication aplicacao, Document documento, TipoDeAviso tipo, IEnumerable<(Wall Parede, string Motivo)> paredes)
        {
            var lista = Lista(documento, criar: true)!;
            var nomes = NomesDasParedes.Do(documento);
            var algum = false;
            foreach (var (parede, motivo) in paredes)
            {
                var id = parede.Id.Value;
                lista[(id, tipo)] = new AvisoDeParede(id, tipo, nomes[id], nomes.Elevacao(id), motivo);
                algum = true;
            }
            if (!algum)
                return;
            Mudou?.Invoke(documento);
            if (SessaoDeEdicao.Ativa?.Documento.Equals(documento) != true)
                QuadroDeAvisos.Abrir(aplicacao, documento);
        }

        /// <summary>A pendência das paredes foi resolvida (completadas, armadas): o aviso delas sai.</summary>
        public static void Resolver(Document documento, IEnumerable<Wall> paredes, TipoDeAviso tipo, bool avisar = true)
        {
            if (Lista(documento, criar: false) is not { } lista)
                return;
            var antes = lista.Count;
            foreach (var parede in paredes)
                lista.Remove((parede.Id.Value, tipo));
            if (avisar && lista.Count != antes)
                Mudou?.Invoke(documento);
        }

        /// <summary>Projeto fechado: os avisos dele somem.</summary>
        public static void Esquecer(Document documento) => PorDocumento.RemoveAll(p => p.Documento.Equals(documento));

        private static Dictionary<(long, TipoDeAviso), AvisoDeParede>? Lista(Document documento, bool criar)
        {
            foreach (var (doc, avisos) in PorDocumento)
                if (doc.IsValidObject && doc.Equals(documento))
                    return avisos;
            PorDocumento.RemoveAll(p => !p.Documento.IsValidObject);
            if (!criar)
                return null;
            var nova = new Dictionary<(long, TipoDeAviso), AvisoDeParede>();
            PorDocumento.Add((documento, nova));
            return nova;
        }
    }
}
