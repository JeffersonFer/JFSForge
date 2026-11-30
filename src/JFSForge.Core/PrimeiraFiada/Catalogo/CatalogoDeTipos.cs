using JFSForge.Core.PrimeiraFiada.Linhas;

namespace JFSForge.Core.PrimeiraFiada.Catalogo
{
    /// <summary>
    /// Associa cada peça (linha + comprimento) ao nome do tipo de família de bloco no projeto (D12).
    /// O padrão de fábrica vem das próprias linhas (<see cref="PecaDaLinha.TipoDeFabrica"/>); o usuário pode editar nas configurações.
    /// </summary>
    public sealed class CatalogoDeTipos
    {
        /// <summary>Id da linha → (comprimento em cm → nome do tipo).</summary>
        public Dictionary<string, Dictionary<int, string>> Tipos { get; set; } = new();

        public static CatalogoDeTipos Fabrica()
        {
            var catalogo = new CatalogoDeTipos();

            foreach (var linha in RegistroDeLinhas.Todas)
            {
                catalogo.Tipos[linha.Id] = linha.Pecas.ToDictionary(peca => peca.ComprimentoCm, peca => peca.TipoDeFabrica);
            }

            return catalogo;
        }

        /// <summary>Nome do tipo para a peça, ou null se o catálogo não tem a peça.</summary>
        public string? NomeDoTipo(string linhaId, int comprimentoCm)
        {
            if (Tipos.TryGetValue(linhaId, out var porComprimento)
                && porComprimento.TryGetValue(comprimentoCm, out var nome)
                && !string.IsNullOrWhiteSpace(nome))
            {
                return nome;
            }

            return null;
        }

        /// <summary>
        /// Acrescenta o nome de fábrica de toda peça que o catálogo ainda não tem (ex.: linha nova, ou catálogo gravado parcialmente).
        /// Nunca altera um nome já definido.
        /// </summary>
        public void CompletarComFabrica()
        {
            Tipos ??= new();

            foreach (var linha in RegistroDeLinhas.Todas)
            foreach (var peca in linha.Pecas)
            {
                if (NomeDoTipo(linha.Id, peca.ComprimentoCm) == null)
                    Definir(linha.Id, peca.ComprimentoCm, peca.TipoDeFabrica);
            }
        }

        public void Definir(string linhaId, int comprimentoCm, string nomeDoTipo)
        {
            if (!Tipos.TryGetValue(linhaId, out var porComprimento))
            {
                porComprimento = new Dictionary<int, string>();
                Tipos[linhaId] = porComprimento;
            }

            porComprimento[comprimentoCm] = nomeDoTipo;
        }
    }
}
