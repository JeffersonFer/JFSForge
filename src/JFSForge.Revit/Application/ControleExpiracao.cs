using System;

namespace JFSForge.Revit.Application
{
    /// <summary>
    /// Data de expiração do trial + fachada simples usada pelos comandos e janelas.
    ///
    /// Toda a decisão de acesso mora no <see cref="Seguranca.PortaoDeSeguranca"/> (licença, travas ligadas pelos
    /// interruptores de <c>build/Seguranca.props</c>, veredito da sessão). Os comandos continuam chamando
    /// <see cref="EstaValido"/> como sempre — sem conhecer nenhuma camada.
    /// </summary>
    public static class ControleExpiracao
    {
        // BUILD 0.9.0: validade até 31/12/2026 (decisão de 07/12/2026: versão e validade só mudam depois dessa data).
        public static readonly DateTime DataExpiracao = new DateTime(2026, 12, 31, 23, 59, 59);

        /// <summary>
        /// O acesso desta sessão do Revit está liberado? Calculado uma vez na abertura (respeita licença e as travas
        /// ligadas); a sessão aberta antes de vencer roda normal até fechar.
        /// </summary>
        public static bool EstaValido() => Seguranca.PortaoDeSeguranca.AcessoLiberado();

        public static string ObterMensagemExpiracao()
        {
            return $"Esta versão do JFS Forge expirou em {DataExpiracao:dd/MM/yyyy}.\n\n" +
                   "Já existe uma versão nova, com funcionalidades atualizadas.";
        }
    }
}
