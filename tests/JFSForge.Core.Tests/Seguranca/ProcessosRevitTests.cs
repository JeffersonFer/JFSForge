using JFSForge.Core.Seguranca;

namespace JFSForge.Core.Tests.Seguranca
{
    public class ProcessosRevitTests
    {
        [Theory]
        [InlineData("Revit")]
        [InlineData("revit")]
        [InlineData("REVIT")]
        [InlineData("  Revit  ")]
        [InlineData("Revit.exe")]
        [InlineData("revit.EXE")]
        public void Reconhece_o_revit(string nome)
        {
            Assert.True(ProcessosRevit.EhRevit(nome));
        }

        [Theory]
        [InlineData("RevitWorksharingMonitor")]
        [InlineData("AutoCAD")]
        [InlineData("notepad")]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(null)]
        public void Ignora_o_resto(string? nome)
        {
            Assert.False(ProcessosRevit.EhRevit(nome));
        }
    }
}
