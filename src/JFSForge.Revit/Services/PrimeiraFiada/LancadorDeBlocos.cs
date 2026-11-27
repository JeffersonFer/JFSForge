using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using JFSForge.Core.PrimeiraFiada.Catalogo;
using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    internal sealed class ResultadoDoLancamento
    {
        public int BlocosNaPrimeiraFiada { get; set; }
        public int BlocosNaSegundaFiada { get; set; }
        public List<string> Avisos { get; } = new();
    }

    /// <summary>
    /// Cria no modelo os blocos planejados (D12): família de Modelo genérico com Comentário de tipo "Bloco", inserida pelo
    /// ponto, girada pela direção da linha. A origem fica no centro do bloco em planta e na base da junta
    /// (o centro do bloco fica 10,5 cm acima: 1 cm de junta + 9,5 cm de meio bloco), como no CompatibilizadorBlocos.
    /// Deve ser chamado dentro de uma transação aberta.
    /// </summary>
    internal static class LancadorDeBlocos
    {
        /// <summary>Altura de uma fiada (bloco de 19 + junta de 1): a 2ª fiada fica 20 cm acima da 1ª.</summary>
        public const double AlturaDaFiadaCm = 20;

        private const string ComentarioDeTipoDoBloco = "Bloco";

        public static ResultadoDoLancamento Lancar(
            Document documento,
            PlanoDaPrimeiraFiada plano,
            IReadOnlyDictionary<string, ParedeLida> paredesProcessadas,
            CatalogoDeTipos catalogo,
            bool incluirSegundaFiadaPrevista)
        {
            var resultado = new ResultadoDoLancamento();
            var tiposDeBloco = TiposDeBlocoDoProjeto(documento);
            var tiposAusentes = new HashSet<string>();

            foreach (var linha in plano.Linhas)
            {
                resultado.BlocosNaPrimeiraFiada += LancarFiada(documento, linha.PrimeiraFiada, alturaDaFiadaCm: 0,
                    paredesProcessadas, catalogo, tiposDeBloco, tiposAusentes);

                if (incluirSegundaFiadaPrevista)
                    resultado.BlocosNaSegundaFiada += LancarFiada(documento, linha.SegundaFiadaPrevista, AlturaDaFiadaCm,
                        paredesProcessadas, catalogo, tiposDeBloco, tiposAusentes);
            }

            foreach (var tipoAusente in tiposAusentes.OrderBy(nome => nome))
                resultado.Avisos.Add($"Tipo de bloco \"{tipoAusente}\" não encontrado no projeto: essas peças não foram lançadas.");

            return resultado;
        }

        /// <summary>Lança só a 2ª fiada (gerada sobre a 1ª existente), 20 cm acima da base de cada parede.</summary>
        public static ResultadoDoLancamento LancarSegundaFiada(
            Document documento,
            IEnumerable<FiadaModulada> segundasFiadas,
            IReadOnlyDictionary<string, ParedeLida> paredesProcessadas,
            CatalogoDeTipos catalogo)
        {
            var resultado = new ResultadoDoLancamento();
            var tiposDeBloco = TiposDeBlocoDoProjeto(documento);
            var tiposAusentes = new HashSet<string>();

            foreach (var fiada in segundasFiadas)
                resultado.BlocosNaSegundaFiada += LancarFiada(documento, fiada, AlturaDaFiadaCm, paredesProcessadas, catalogo, tiposDeBloco, tiposAusentes);

            foreach (var tipoAusente in tiposAusentes.OrderBy(nome => nome))
                resultado.Avisos.Add($"Tipo de bloco \"{tipoAusente}\" não encontrado no projeto: essas peças não foram lançadas.");

            return resultado;
        }

        private static int LancarFiada(
            Document documento,
            FiadaModulada fiada,
            double alturaDaFiadaCm,
            IReadOnlyDictionary<string, ParedeLida> paredesProcessadas,
            CatalogoDeTipos catalogo,
            Dictionary<string, FamilySymbol> tiposDeBloco,
            HashSet<string> tiposAusentes)
        {
            var direcao = fiada.Linha.Direcao;
            var anguloDaLinha = Math.Atan2(direcao.Y, direcao.X);
            var blocosCriados = 0;

            foreach (var peca in fiada.Pecas)
            {
                // Peças de vizinhas que estão na mesma linha não são lançadas (D2).
                if (!paredesProcessadas.TryGetValue(peca.ParedeId, out var paredeDona))
                    continue;

                var nomeDoTipo = catalogo.NomeDoTipo(fiada.Entrada.Blocos.Id, peca.Peca.ComprimentoCm) ?? peca.Peca.TipoDeFabrica;
                if (!tiposDeBloco.TryGetValue(nomeDoTipo, out var tipo))
                {
                    tiposAusentes.Add(nomeDoTipo);
                    continue;
                }

                if (!tipo.IsActive)
                    tipo.Activate();

                var centroEmPlanta = fiada.CentroEmPlanta(peca);
                var pontoDeInsercao = new XYZ(
                    LeitorDeParedes.EmUnidadesInternas(centroEmPlanta.X),
                    LeitorDeParedes.EmUnidadesInternas(centroEmPlanta.Y),
                    LeitorDeParedes.EmUnidadesInternas(paredeDona.CotaDaBaseCm + alturaDaFiadaCm));

                var bloco = documento.Create.NewFamilyInstance(pontoDeInsercao, tipo, StructuralType.NonStructural);

                if (Math.Abs(anguloDaLinha) > 1e-9)
                {
                    var eixoDeGiro = Line.CreateBound(pontoDeInsercao, pontoDeInsercao + XYZ.BasisZ);
                    ElementTransformUtils.RotateElement(documento, bloco.Id, eixoDeGiro, anguloDaLinha);
                }

                blocosCriados++;
            }

            return blocosCriados;
        }

        /// <summary>
        /// Tipos de bloco do projeto, pelo nome. Prefere os que têm Comentário de tipo "Bloco";
        /// usa os demais tipos de Modelo genérico só se o nome não existir entre eles.
        /// </summary>
        private static Dictionary<string, FamilySymbol> TiposDeBlocoDoProjeto(Document documento)
        {
            var tiposDeModeloGenerico = new FilteredElementCollector(documento)
                .OfClass(typeof(FamilySymbol))
                .OfCategory(BuiltInCategory.OST_GenericModel)
                .Cast<FamilySymbol>()
                .ToList();

            bool EhBloco(FamilySymbol tipo)
                => tipo.get_Parameter(BuiltInParameter.ALL_MODEL_TYPE_COMMENTS)?.AsString() == ComentarioDeTipoDoBloco;

            var tiposPorNome = new Dictionary<string, FamilySymbol>();
            foreach (var tipo in tiposDeModeloGenerico.OrderByDescending(EhBloco))
                tiposPorNome.TryAdd(tipo.Name, tipo);

            return tiposPorNome;
        }
    }
}
