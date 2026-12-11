using System;
using System.IO;
using JFSForge.Core.Seguranca;

namespace JFSForge.Revit.Application.Seguranca
{
    /// <summary>
    /// Camada 5 (lado Revit) — lê o <c>.lic</c> de <c>%ProgramData%\JFSForge\licenca.lic</c> e confere
    /// com a chave pública embutida + a impressão desta máquina + o relógio atual. Uma licença válida
    /// é o teto offline: autoriza acima do trial (Camada 0). Sem <c>.lic</c> válido → trial.
    /// Nunca lança (falha → não autoriza, cai no trial).
    /// </summary>
    internal static class GuardiaoDeLicenca
    {
        private static readonly string CaminhoLicenca = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "JFSForge", "licenca.lic");

        /// <returns><c>true</c> só quando há um <c>.lic</c> assinado, desta máquina e dentro da validade.</returns>
        public static bool Autoriza()
        {
            try
            {
                if (!File.Exists(CaminhoLicenca))
                    return false;

                var conteudo = File.ReadAllText(CaminhoLicenca);
                var impressao = ColetorDeImpressao.Obter();
                var resultado = VerificadorDeLicenca.Verificar(
                    conteudo, ChavePublicaLicenca.Spki, impressao, DateTime.UtcNow);

                return resultado.Estado == EstadoLicenca.Valida;
            }
            catch
            {
                return false;
            }
        }
    }
}
