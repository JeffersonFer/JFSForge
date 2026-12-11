using Microsoft.Win32;
using JFSForge.Core.Seguranca;

namespace JFSForge.Revit.Application.Seguranca
{
    /// <summary>
    /// Armazém no Registro, em HKLM (máquina, sobrevive a troca de perfil de usuário).
    /// Leitura funciona para usuário comum; gravação exige admin OU a permissão que o instalador concede
    /// (<c>[Registry] users-modify</c> no JFSForge.iss). Sem ela a gravação falha e este armazém simplesmente
    /// fica FORA do manifesto (<see cref="RegistroControle.Participantes"/>) — a ausência dele nunca é cobrada
    /// como "cópia apagada". A consolidação toma o MÁXIMO entre os armazéns, logo uma cópia de HKLM desatualizada
    /// não atrapalha. O valor gravado é o blob cifrado/selado da Camada 2 (via protetor).
    /// </summary>
    internal sealed class ArmazenamentoRegistro : IArmazenamentoControle
    {
        private readonly string _subChave;
        private readonly string _valor;
        private readonly IProtetorDeRegistro _protetor;

        public ArmazenamentoRegistro(string nome, string subChave, string valor, IProtetorDeRegistro protetor)
        {
            Nome = nome;
            _subChave = subChave;
            _valor = valor;
            _protetor = protetor;
        }

        public string Nome { get; }

        public LeituraControle Ler()
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
                using var chave = baseKey.OpenSubKey(_subChave, writable: false);
                if (chave is null)
                    return LeituraControle.Ausente; // chave inexistente = cópia apagada/nunca criada

                if (chave.GetValue(_valor) is not string conteudo || string.IsNullOrWhiteSpace(conteudo))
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

                using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
                using var chave = baseKey.CreateSubKey(_subChave, writable: true);
                if (chave is null)
                    return false;

                chave.SetValue(_valor, conteudo, RegistryValueKind.String);
                return true;
            }
            catch
            {
                return false; // tipicamente UnauthorizedAccessException sem admin
            }
        }
    }
}
