using JFSForge.Core.Seguranca;

namespace JFSForge.Revit.Application.Seguranca
{
    /// <summary>
    /// Um local onde o estado de controle (Camada 1) é guardado de forma redundante.
    /// As implementações nunca lançam: traduzem qualquer falha em
    /// <see cref="EstadoLeitura.Inacessivel"/> na leitura e em <c>false</c> na gravação.
    /// </summary>
    internal interface IArmazenamentoControle
    {
        /// <summary>Nome curto do armazém, só para diagnóstico.</summary>
        string Nome { get; }

        LeituraControle Ler();

        /// <summary>Grava o registro. Retorna <c>false</c> se não foi possível (ex.: sem permissão).</summary>
        bool Gravar(RegistroControle registro);
    }
}
