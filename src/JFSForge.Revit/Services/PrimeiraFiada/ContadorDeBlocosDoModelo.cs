using Autodesk.Revit.DB;
using JFSForge.Core.PrimeiraFiada.Acompanhamento;
using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Revit.Domain;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>
    /// Conta os blocos do modelo inteiro (todas as fiadas, todas as paredes) por linha e comprimento de peça,
    /// para a janela "Acompanhar". Bloco = Modelo genérico com Comentário de tipo "Bloco"; a linha vem da espessura
    /// (Largura → 14x39 / 19x39) e a peça do comprimento.
    /// </summary>
    internal static class ContadorDeBlocosDoModelo
    {
        /// <summary>Tolerância ao casar a largura do bloco com a espessura de uma linha.</summary>
        private const double ToleranciaDeEspessuraCm = 2;

        public static ContagemDeBlocos Contar(Document documento)
        {
            var contagem = new ContagemDeBlocos { Momento = DateTime.Now };

            var instancias = new FilteredElementCollector(documento)
                .OfCategory(BuiltInCategory.OST_GenericModel)
                .WhereElementIsNotElementType()
                .OfType<FamilyInstance>();

            foreach (var instancia in instancias)
            {
                if (!RevitElementoIdentificador.IsBloco(instancia))
                    continue;

                var larguraInterna = instancia.Symbol.LookupParameter("Largura")?.AsDouble();
                var comprimentoInterno = instancia.Symbol.LookupParameter("Comprimento")?.AsDouble();
                if (larguraInterna == null || comprimentoInterno == null)
                    continue;

                var espessuraCm = UnitUtils.ConvertFromInternalUnits(larguraInterna.Value, UnitTypeId.Centimeters);
                var comprimentoCm = (int)Math.Round(UnitUtils.ConvertFromInternalUnits(comprimentoInterno.Value, UnitTypeId.Centimeters));

                var linha = RegistroDeLinhas.PorEspessura(espessuraCm, ToleranciaDeEspessuraCm);
                if (linha == null)
                    continue;

                if (!contagem.PorLinha.TryGetValue(linha.Id, out var porComprimento))
                {
                    porComprimento = new Dictionary<int, int>();
                    contagem.PorLinha[linha.Id] = porComprimento;
                }

                porComprimento[comprimentoCm] = porComprimento.GetValueOrDefault(comprimentoCm) + 1;
            }

            return contagem;
        }
    }
}
