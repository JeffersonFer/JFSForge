using System;
using JFSForge.Core.Seguranca;

namespace JFSForge.Core.Tests.Seguranca
{
    public class DecisorDeRemocaoTests
    {
        private static readonly DateTime Expira = new(2026, 12, 31, 23, 59, 59);

        [Fact]
        public void Antes_da_expiracao_nao_remove()
        {
            Assert.False(DecisorDeRemocao.DeveRemover(Expira.AddSeconds(-1), Expira, licencaAutoriza: false));
        }

        [Fact]
        public void Exatamente_na_data_nao_remove()
        {
            Assert.False(DecisorDeRemocao.DeveRemover(Expira, Expira, licencaAutoriza: false));
        }

        [Fact]
        public void Depois_da_expiracao_sem_licenca_remove()
        {
            Assert.True(DecisorDeRemocao.DeveRemover(Expira.AddSeconds(1), Expira, licencaAutoriza: false));
        }

        [Fact]
        public void Licenca_valida_nunca_remove_mesmo_expirado()
        {
            Assert.False(DecisorDeRemocao.DeveRemover(Expira.AddYears(5), Expira, licencaAutoriza: true));
        }

        [Fact]
        public void Relogio_atrasado_para_antes_da_expiracao_nao_remove()
        {
            // Mesmo que o ControleExpiracao.EstaValido() recusasse por relógio atrasado (fraude),
            // a remoção só olha a data fixa: um "agora" anterior à expiração nunca dispara.
            Assert.False(DecisorDeRemocao.DeveRemover(new DateTime(2020, 1, 1), Expira, licencaAutoriza: false));
        }
    }
}
