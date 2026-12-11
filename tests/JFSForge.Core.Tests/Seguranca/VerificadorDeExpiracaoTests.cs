using System;
using JFSForge.Core.Seguranca;

namespace JFSForge.Core.Tests.Seguranca
{
    public class VerificadorDeExpiracaoTests
    {
        private static readonly DateTime Expira = new(2026, 12, 31, 23, 59, 59);

        [Fact]
        public void Antes_da_data_e_valido()
        {
            Assert.True(VerificadorDeExpiracao.TrialValido(Expira.AddSeconds(-1), Expira));
        }

        [Fact]
        public void Exatamente_na_data_ainda_e_valido()
        {
            Assert.True(VerificadorDeExpiracao.TrialValido(Expira, Expira));
        }

        [Fact]
        public void Depois_da_data_nao_e_valido()
        {
            Assert.False(VerificadorDeExpiracao.TrialValido(Expira.AddSeconds(1), Expira));
        }
    }
}
