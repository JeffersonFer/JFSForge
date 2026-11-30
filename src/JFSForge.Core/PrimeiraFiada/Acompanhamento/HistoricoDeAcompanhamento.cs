namespace JFSForge.Core.PrimeiraFiada.Acompanhamento
{
    /// <summary>
    /// Histórico de instantâneos do quantitativo de blocos, gravado no projeto (Extensible Storage).
    /// Cada "Atualizar" na janela Acompanhar acrescenta um <see cref="ContagemDeBlocos"/>.
    /// </summary>
    public sealed class HistoricoDeAcompanhamento
    {
        /// <summary>Quantos instantâneos no máximo ficam guardados (os mais antigos saem).</summary>
        public const int MaximoDeRegistros = 100;

        /// <summary>Do mais antigo para o mais novo.</summary>
        public List<ContagemDeBlocos> Registros { get; set; } = new();

        /// <summary>Acrescenta um instantâneo e descarta os mais antigos acima do limite.</summary>
        public void Acrescentar(ContagemDeBlocos contagem)
        {
            Registros.Add(contagem);
            if (Registros.Count > MaximoDeRegistros)
                Registros.RemoveRange(0, Registros.Count - MaximoDeRegistros);
        }
    }
}
