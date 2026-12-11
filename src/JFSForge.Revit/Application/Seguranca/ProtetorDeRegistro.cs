using JFSForge.Core.Seguranca;

namespace JFSForge.Revit.Application.Seguranca
{
    internal enum EstadoProtecao
    {
        /// <summary>Descifrou e o selo HMAC confere.</summary>
        Valido,

        /// <summary>Descifrou, mas o conteúdo/selo foi editado (ou a impressão da máquina mudou).</summary>
        Adulterado,

        /// <summary>Não deu para descifrar/interpretar (outra máquina, corrupção, versão desconhecida).</summary>
        Ilegivel,
    }

    internal readonly record struct ResultadoProtecao(EstadoProtecao Estado, RegistroControle? Registro)
    {
        /// <summary>
        /// Traduz para a leitura da Camada 1: adulterado conta como AUSENTE (vira fraude quando
        /// outra cópia válida existe — é o anti-editar); ilegível é IGNORADO (não conclui apagamento).
        /// </summary>
        public LeituraControle ParaLeitura() => Estado switch
        {
            EstadoProtecao.Valido => LeituraControle.DePresente(Registro!),
            EstadoProtecao.Adulterado => LeituraControle.Ausente,
            _ => LeituraControle.Inacessivel,
        };
    }

    /// <summary>Cifra/sela e abre/confere um <see cref="RegistroControle"/> para gravação (Camada 2).</summary>
    internal interface IProtetorDeRegistro
    {
        /// <summary>Produz o texto a ser gravado, ou <c>null</c> se não foi possível proteger.</summary>
        string? Proteger(RegistroControle registro);

        ResultadoProtecao Desproteger(string armazenado);
    }

    /// <summary>
    /// Camada 2 DESLIGADA (<c>TravaProtecao=false</c>): grava o registro em texto puro, sem cifra nem selo.
    /// Conteúdo de outro formato (ex.: um blob DPAPI de quando a proteção estava ligada) é ilegível → ignorado,
    /// nunca vira "cópia apagada".
    /// </summary>
    internal sealed class ProtetorTransparente : IProtetorDeRegistro
    {
        public string? Proteger(RegistroControle registro) => registro.Serializar();

        public ResultadoProtecao Desproteger(string armazenado)
        {
            var registro = RegistroControle.TentarDesserializar(armazenado);
            return registro is null
                ? new ResultadoProtecao(EstadoProtecao.Ilegivel, null)
                : new ResultadoProtecao(EstadoProtecao.Valido, registro);
        }
    }

    /// <summary>
    /// Compõe a Camada 2: HMAC selado (Core, <see cref="RegistroSelado"/>) por dentro do DPAPI de
    /// máquina (<see cref="ProtetorDpapi"/>). A <see cref="_impressaoMaquina"/> amarra o selo ao PC;
    /// na Camada 2 vem vazia — a Camada 3 injeta a impressão real (MachineGuid + serial do volume).
    /// </summary>
    internal sealed class ProtetorDeRegistro : IProtetorDeRegistro
    {
        private readonly string _impressaoMaquina;

        public ProtetorDeRegistro(string impressaoMaquina) => _impressaoMaquina = impressaoMaquina;

        public string? Proteger(RegistroControle registro)
        {
            var selado = RegistroSelado.Selar(registro, _impressaoMaquina);
            return ProtetorDpapi.Proteger(selado);
        }

        public ResultadoProtecao Desproteger(string armazenado)
        {
            var plano = ProtetorDpapi.Desproteger(armazenado);
            if (plano is null)
                return new ResultadoProtecao(EstadoProtecao.Ilegivel, null);

            var aberto = RegistroSelado.Abrir(plano, _impressaoMaquina);
            return aberto.Estado switch
            {
                EstadoAbertura.Valido => new ResultadoProtecao(EstadoProtecao.Valido, aberto.Registro),
                EstadoAbertura.Adulterado => new ResultadoProtecao(EstadoProtecao.Adulterado, null),
                _ => new ResultadoProtecao(EstadoProtecao.Ilegivel, null),
            };
        }
    }
}
