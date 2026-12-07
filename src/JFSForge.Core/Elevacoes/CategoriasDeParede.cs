using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;

namespace JFSForge.Core.Elevacoes
{
    /// <summary>
    /// Uma categoria de parede (Estrutural, Vedação, Arrimo, Muro...): as paredes cujo tipo tem este comentário de tipo.
    /// Só as paredes de categorias incluídas ganham elevação, entram na lista de tipos e na renumeração.
    /// </summary>
    public sealed class CategoriaDeParede
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Nome { get; set; } = string.Empty;

        /// <summary>O comentário de tipo procurado (sem diferença de maiúsculas, acentos e espaços nas pontas).</summary>
        public string Comentario { get; set; } = string.Empty;

        public bool Incluir { get; set; }

        /// <summary>Estrutural e Vedação: vêm de fábrica e não podem ser apagadas (o comentário e o incluir mudam).</summary>
        [JsonIgnore]
        public bool Padrao => Id is CategoriasDeParede.IdEstrutural or CategoriasDeParede.IdVedacao;
    }

    /// <summary>Categorias de fábrica, a classificação de uma parede pelo comentário de tipo e a validação da lista.</summary>
    public static class CategoriasDeParede
    {
        public const string IdEstrutural = "estrutural";
        public const string IdVedacao = "vedacao";

        /// <summary>Estrutural (incluída) e Vedação (fora), cada uma buscando o próprio nome no comentário de tipo.</summary>
        public static List<CategoriaDeParede> DeFabrica() => new()
        {
            new CategoriaDeParede { Id = IdEstrutural, Nome = "Estrutural", Comentario = "Estrutural", Incluir = true },
            new CategoriaDeParede { Id = IdVedacao, Nome = "Vedação", Comentario = "Vedação", Incluir = false },
        };

        /// <summary>A categoria do comentário de tipo (a primeira que bate); null se nenhuma.</summary>
        public static CategoriaDeParede? Da(IEnumerable<CategoriaDeParede> categorias, string? comentario)
        {
            var procurado = Normalizar(comentario);
            return procurado.Length == 0 ? null : categorias.FirstOrDefault(categoria => Normalizar(categoria.Comentario) == procurado);
        }

        /// <summary>Sem espaços nas pontas, minúsculas e sem acentos: "  Vedação " e "vedacao" são o mesmo comentário.</summary>
        public static string Normalizar(string? texto)
        {
            if (string.IsNullOrWhiteSpace(texto))
                return string.Empty;

            var semAcento = new StringBuilder();
            foreach (var letra in texto.Trim().Normalize(NormalizationForm.FormD))
                if (CharUnicodeInfo.GetUnicodeCategory(letra) != UnicodeCategory.NonSpacingMark)
                    semAcento.Append(letra);
            return semAcento.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();
        }

        /// <summary>O que impede gravar a lista; null se está boa. Nome e comentário obrigatórios e sem repetir; as de fábrica ficam.</summary>
        public static string? Problema(IReadOnlyCollection<CategoriaDeParede> categorias)
        {
            if (categorias.All(categoria => categoria.Id != IdEstrutural) || categorias.All(categoria => categoria.Id != IdVedacao))
                return "As categorias Estrutural e Vedação não podem ser apagadas.";
            if (categorias.Any(categoria => Normalizar(categoria.Nome).Length == 0))
                return "Toda categoria precisa de um nome.";
            if (categorias.Any(categoria => Normalizar(categoria.Comentario).Length == 0))
                return "Toda categoria precisa do comentário de tipo que ela procura.";
            if (Repetido(categorias.Select(categoria => categoria.Nome)) is { } nome)
                return $"Duas categorias com o nome \"{nome}\".";
            if (Repetido(categorias.Select(categoria => categoria.Comentario)) is { } comentario)
                return $"Duas categorias procuram o comentário \"{comentario}\".";
            return null;
        }

        private static string? Repetido(IEnumerable<string> textos) =>
            textos.GroupBy(Normalizar).FirstOrDefault(grupo => grupo.Count() > 1)?.First().Trim();
    }
}
