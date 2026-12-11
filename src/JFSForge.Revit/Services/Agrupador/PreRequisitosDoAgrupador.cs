using Autodesk.Revit.DB;
using JFSForge.Revit.Domain;
using JFSForge.Revit.Services.Elevacoes;

namespace JFSForge.Revit.Services.Agrupador
{
    /// <summary>Resultado da conferência G2: o que impede ligar e o que é só informação.</summary>
    internal sealed class ConferenciaDoAgrupador
    {
        /// <summary>Paredes estruturais sem elevação vinculada (G2.1) — impede ligar/editar.</summary>
        public List<ElementId> ParedesSemElevacao { get; } = new();

        /// <summary>Avisos que não impedem (grupos ignorados, leitura, pendências de fases futuras).</summary>
        public List<string> Informacoes { get; } = new();

        public bool PodeLigar => ParedesSemElevacao.Count == 0;
    }

    /// <summary>
    /// G2: pré-requisitos do agrupador avançado. Hoje impede: parede estrutural sem elevação vinculada (o modo de edição
    /// abre a elevação da mestra). Grupos que não servem de fonte não impedem: são tratados como paredes únicas.
    /// </summary>
    internal static class PreRequisitosDoAgrupador
    {
        public static ConferenciaDoAgrupador Conferir(Document documento, LeituraDoAgrupador leitura)
        {
            var conferencia = new ConferenciaDoAgrupador();

            var comElevacao = RepositorioDeElevacoes.Carregar(documento).Conjuntos
                .Where(c => c.Elevacao is not null)
                .SelectMany(c => c.Paredes)
                .ToHashSet();

            conferencia.ParedesSemElevacao.AddRange(new FilteredElementCollector(documento)
                .OfClass(typeof(Wall))
                .WhereElementIsNotElementType()
                .Where(RevitElementoIdentificador.IsParedeEstrutural)
                .Where(parede => !comElevacao.Contains(parede.Id.Value))
                .Select(parede => parede.Id));

            conferencia.Informacoes.AddRange(leitura.GruposIgnorados.Select(g => g + " Tratado como paredes únicas."));
            conferencia.Informacoes.AddRange(leitura.Avisos);
            conferencia.Informacoes.Add("Aço horizontal é replicado pela marca de dono, gravada pelo Armador. Em projeto antigo, arme de novo para marcar (ou o OK do editor marca pela posição).");
            return conferencia;
        }
    }
}
