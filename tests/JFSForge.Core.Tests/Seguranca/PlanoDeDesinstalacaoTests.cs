using System.IO;
using System.Linq;
using JFSForge.Core.Seguranca;

namespace JFSForge.Core.Tests.Seguranca
{
    public class PlanoDeDesinstalacaoTests
    {
        private const string PD = @"C:\ProgramData";
        private const string PF = @"C:\Program Files";

        [Fact]
        public void Addins_ate_2026_ficam_em_programdata()
        {
            var plano = PlanoDeDesinstalacao.Construir(PD, PF, new[] { 2025, 2026 });

            Assert.Contains(plano, a => !a.EhDiretorio &&
                a.Caminho == Path.Combine(PD, "Autodesk", "Revit", "Addins", "2025", "JFSForge.2025.addin"));
            Assert.Contains(plano, a => !a.EhDiretorio &&
                a.Caminho == Path.Combine(PD, "Autodesk", "Revit", "Addins", "2026", "JFSForge.2026.addin"));
        }

        [Fact]
        public void Addin_2027_fica_em_program_files()
        {
            var plano = PlanoDeDesinstalacao.Construir(PD, PF, new[] { 2027 });

            Assert.Contains(plano, a => !a.EhDiretorio &&
                a.Caminho == Path.Combine(PF, "Autodesk", "Revit", "Addins", "2027", "JFSForge.2027.addin"));
        }

        [Fact]
        public void Inclui_as_pastas_de_dll_por_ano_e_a_raiz()
        {
            var plano = PlanoDeDesinstalacao.Construir(PD, PF, new[] { 2025, 2026, 2027 });

            Assert.Contains(plano, a => a.EhDiretorio && a.Caminho == Path.Combine(PD, "JFSForge", "DLLs", "2025"));
            Assert.Contains(plano, a => a.EhDiretorio && a.Caminho == Path.Combine(PD, "JFSForge", "DLLs", "2027"));
            Assert.Contains(plano, a => a.EhDiretorio && a.Caminho == Path.Combine(PD, "JFSForge"));
        }

        [Fact]
        public void Addins_vem_antes_das_dlls_e_a_raiz_por_ultimo()
        {
            var plano = PlanoDeDesinstalacao.Construir(PD, PF, new[] { 2025, 2026, 2027 }).ToList();

            var ultimoAddin = plano.FindLastIndex(a => a.Caminho.EndsWith(".addin"));
            var primeiraDll = plano.FindIndex(a => a.EhDiretorio && a.Caminho.Contains(Path.Combine("JFSForge", "DLLs")));
            var raiz = plano.FindIndex(a => a.Caminho == Path.Combine(PD, "JFSForge"));

            Assert.True(ultimoAddin < primeiraDll, "os .addin devem vir antes das DLLs");
            Assert.Equal(plano.Count - 1, raiz); // a raiz é o último alvo
        }

        [Fact]
        public void Raiz_e_apagada_depois_de_tudo_que_ela_contem()
        {
            var plano = PlanoDeDesinstalacao.Construir(PD, PF, new[] { 2025 }).ToList();
            var raiz = Path.Combine(PD, "JFSForge");

            var idxRaiz = plano.FindIndex(a => a.Caminho == raiz);
            var contidos = plano.Where((a, i) => i != idxRaiz && a.Caminho.StartsWith(raiz + Path.DirectorySeparatorChar));

            Assert.All(contidos, a => Assert.True(plano.FindIndex(x => x.Caminho == a.Caminho) < idxRaiz));
        }
    }
}
