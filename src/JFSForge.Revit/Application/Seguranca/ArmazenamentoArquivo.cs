using System.IO;
using JFSForge.Core.Seguranca;

namespace JFSForge.Revit.Application.Seguranca
{
    /// <summary>
    /// Armazém em arquivo. Serve tanto para a cópia principal em ProgramData quanto para a
    /// 3ª cópia discreta (<paramref name="ocultar"/> marca Hidden + System). O conteúdo gravado é
    /// o blob cifrado/selado da Camada 2 — o armazém não conhece o formato, só delega ao protetor.
    /// </summary>
    internal sealed class ArmazenamentoArquivo : IArmazenamentoControle
    {
        private readonly string _caminho;
        private readonly bool _ocultar;
        private readonly IProtetorDeRegistro _protetor;

        public ArmazenamentoArquivo(string nome, string caminho, bool ocultar, IProtetorDeRegistro protetor)
        {
            Nome = nome;
            _caminho = caminho;
            _ocultar = ocultar;
            _protetor = protetor;
        }

        public string Nome { get; }

        public LeituraControle Ler()
        {
            try
            {
                var pasta = Path.GetDirectoryName(_caminho);
                if (pasta is not null && !Directory.Exists(pasta))
                    return LeituraControle.Ausente; // pasta-pai some: trata como vazio (seed recria)

                if (!File.Exists(_caminho))
                    return LeituraControle.Ausente;

                var conteudo = File.ReadAllText(_caminho);
                if (string.IsNullOrWhiteSpace(conteudo))
                    return LeituraControle.Ausente;

                return _protetor.Desproteger(conteudo).ParaLeitura();
            }
            catch
            {
                return LeituraControle.Inacessivel;
            }
        }

        public bool Gravar(RegistroControle registro)
        {
            try
            {
                var conteudo = _protetor.Proteger(registro);
                if (conteudo is null)
                    return false;

                var pasta = Path.GetDirectoryName(_caminho);
                if (pasta is not null)
                    Directory.CreateDirectory(pasta);

                // Remove atributos antes de reescrever (Hidden/System impedem WriteAllText por cima).
                if (File.Exists(_caminho))
                    File.SetAttributes(_caminho, FileAttributes.Normal);

                File.WriteAllText(_caminho, conteudo);

                if (_ocultar)
                    File.SetAttributes(_caminho, FileAttributes.Hidden | FileAttributes.System);

                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
