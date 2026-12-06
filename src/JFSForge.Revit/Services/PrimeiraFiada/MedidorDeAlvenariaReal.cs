using Autodesk.Revit.DB;
using JFSForge.Core.PrimeiraFiada.Acompanhamento;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>
    /// Quantitativo real de alvenaria do arquivo (um arquivo = um pavimento), para a janela "Acompanhar".
    /// Área de parede = soma do parâmetro de instância "Área do Bloco" dos Enrijecedores estruturais com Comentário de
    /// tipo começando em "BE" + soma de largura bruta × altura bruta das portas e janelas com Comentário de tipo
    /// "Estrutural". Aço = soma do parâmetro de instância "Massa" dos Equipamentos especiais com Comentário de tipo
    /// "Barra Vertical" ou "Barra Horizontal". Graute = soma do parâmetro "Volume" dos Modelos genéricos com Comentário
    /// de tipo "Pilarete" e dos Quadros estruturais com Comentário de tipo "Graute Horizontal".
    /// </summary>
    internal static class MedidorDeAlvenariaReal
    {
        private const string PrefixoDoBloco = "BE";
        private const string ParametroDaAreaDoBloco = "Área do Bloco";
        private const string ComentarioDaAbertura = "Estrutural";
        private const string ComentarioDaBarraVertical = "Barra Vertical";
        private const string ComentarioDaBarraHorizontal = "Barra Horizontal";
        private const string ParametroDaMassa = "Massa";
        private const string ComentarioDoPilarete = "Pilarete";
        private const string ComentarioDoGrauteHorizontal = "Graute Horizontal";
        private const string ParametroDoVolume = "Volume";

        public static QuantitativoDeAlvenaria Medir(Document documento)
        {
            var quantitativo = new QuantitativoDeAlvenaria();
            MedirBlocos(documento, quantitativo);
            MedirAberturas(documento, quantitativo);
            MedirAco(documento, quantitativo);
            MedirGraute(documento, quantitativo);
            return quantitativo;
        }

        private static void MedirBlocos(Document documento, QuantitativoDeAlvenaria quantitativo)
        {
            var enrijecedores = new FilteredElementCollector(documento)
                .OfCategory(BuiltInCategory.OST_StructuralStiffener)
                .WhereElementIsNotElementType()
                .OfType<FamilyInstance>();

            foreach (var instancia in enrijecedores)
            {
                var comentario = ComentarioDeTipo(instancia);
                if (comentario == null || !comentario.StartsWith(PrefixoDoBloco, StringComparison.Ordinal))
                    continue;

                var areaM2 = AreaEmM2(instancia.LookupParameter(ParametroDaAreaDoBloco));
                if (areaM2 == null)
                {
                    quantitativo.BlocosSemArea++;
                    continue;
                }

                quantitativo.AreaDosBlocosM2 += areaM2.Value;
            }
        }

        private static void MedirAberturas(Document documento, QuantitativoDeAlvenaria quantitativo)
        {
            var categorias = new ElementMulticategoryFilter(new[] { BuiltInCategory.OST_Doors, BuiltInCategory.OST_Windows });
            var aberturas = new FilteredElementCollector(documento)
                .WherePasses(categorias)
                .WhereElementIsNotElementType()
                .OfType<FamilyInstance>();

            foreach (var instancia in aberturas)
            {
                if (ComentarioDeTipo(instancia) != ComentarioDaAbertura)
                    continue;

                var larguraM = MedidaEmMetros(instancia, BuiltInParameter.FAMILY_ROUGH_WIDTH_PARAM);
                var alturaM = MedidaEmMetros(instancia, BuiltInParameter.FAMILY_ROUGH_HEIGHT_PARAM);
                if (larguraM is not > 0 || alturaM is not > 0)
                {
                    quantitativo.AberturasSemMedida++;
                    continue;
                }

                quantitativo.AreaDasAberturasM2 += larguraM.Value * alturaM.Value;
            }
        }

        private static void MedirAco(Document documento, QuantitativoDeAlvenaria quantitativo)
        {
            double verticalKg = 0, horizontalKg = 0;

            var equipamentos = new FilteredElementCollector(documento)
                .OfCategory(BuiltInCategory.OST_SpecialityEquipment)
                .WhereElementIsNotElementType()
                .OfType<FamilyInstance>();

            foreach (var instancia in equipamentos)
            {
                var comentario = ComentarioDeTipo(instancia);
                var ehVertical = comentario == ComentarioDaBarraVertical;
                if (!ehVertical && comentario != ComentarioDaBarraHorizontal)
                    continue;

                var massaKg = MassaEmKg(instancia.LookupParameter(ParametroDaMassa));
                if (massaKg == null)
                {
                    quantitativo.BarrasSemMassa++;
                    continue;
                }

                if (ehVertical)
                    verticalKg += massaKg.Value;
                else
                    horizontalKg += massaKg.Value;
            }

            quantitativo.AcoVerticalKg = verticalKg;
            quantitativo.AcoHorizontalKg = horizontalKg;
            quantitativo.AcoKg = verticalKg + horizontalKg;
        }

        private static void MedirGraute(Document documento, QuantitativoDeAlvenaria quantitativo)
        {
            var pilaretesM3 = SomarVolumes(documento, BuiltInCategory.OST_GenericModel, ComentarioDoPilarete, quantitativo);
            var horizontalM3 = SomarVolumes(documento, BuiltInCategory.OST_StructuralFraming, ComentarioDoGrauteHorizontal, quantitativo);

            quantitativo.GrauteDosPilaretesM3 = pilaretesM3;
            quantitativo.GrauteHorizontalM3 = horizontalM3;
            quantitativo.GrauteM3 = pilaretesM3 + horizontalM3;
        }

        /// <summary>Soma do "Volume" (m³) das instâncias da categoria com o Comentário de tipo dado.</summary>
        private static double SomarVolumes(Document documento, BuiltInCategory categoria, string comentario,
            QuantitativoDeAlvenaria quantitativo)
        {
            double somaM3 = 0;

            var instancias = new FilteredElementCollector(documento)
                .OfCategory(categoria)
                .WhereElementIsNotElementType()
                .OfType<FamilyInstance>();

            foreach (var instancia in instancias)
            {
                if (ComentarioDeTipo(instancia) != comentario)
                    continue;

                var volumeM3 = VolumeEmM3(instancia.LookupParameter(ParametroDoVolume));
                if (volumeM3 == null)
                {
                    quantitativo.GrautesSemVolume++;
                    continue;
                }

                somaM3 += volumeM3.Value;
            }

            return somaM3;
        }

        /// <summary>
        /// Valor de um parâmetro de volume em m³. Se o parâmetro é do tipo Volume, converte das unidades internas (pés³);
        /// se é um número sem unidade, o valor já está em m³.
        /// </summary>
        private static double? VolumeEmM3(Parameter? parametro)
        {
            if (parametro == null || !parametro.HasValue || parametro.StorageType != StorageType.Double)
                return null;

            var valor = parametro.AsDouble();
            return parametro.Definition.GetDataType() == SpecTypeId.Volume
                ? UnitUtils.ConvertFromInternalUnits(valor, UnitTypeId.CubicMeters)
                : valor;
        }

        /// <summary>
        /// Valor de um parâmetro de massa em kg. Se o parâmetro é do tipo Massa, converte das unidades internas;
        /// se é um número sem unidade, o valor já está em kg.
        /// </summary>
        private static double? MassaEmKg(Parameter? parametro)
        {
            if (parametro == null || !parametro.HasValue || parametro.StorageType != StorageType.Double)
                return null;

            var valor = parametro.AsDouble();
            return parametro.Definition.GetDataType() == SpecTypeId.Mass
                ? UnitUtils.ConvertFromInternalUnits(valor, UnitTypeId.Kilograms)
                : valor;
        }

        private static string? ComentarioDeTipo(FamilyInstance instancia)
            => instancia.Symbol?.get_Parameter(BuiltInParameter.ALL_MODEL_TYPE_COMMENTS)?.AsString();

        /// <summary>
        /// Valor de um parâmetro de área em m². Se o parâmetro é do tipo Área, converte das unidades internas (pés²);
        /// se é um número sem unidade, o valor já está em m².
        /// </summary>
        private static double? AreaEmM2(Parameter? parametro)
        {
            if (parametro == null || !parametro.HasValue || parametro.StorageType != StorageType.Double)
                return null;

            var valor = parametro.AsDouble();
            return parametro.Definition.GetDataType() == SpecTypeId.Area
                ? UnitUtils.ConvertFromInternalUnits(valor, UnitTypeId.SquareMeters)
                : valor;
        }

        /// <summary>Medida (largura ou altura bruta) em metros: da instância e, se não tiver, do tipo.</summary>
        private static double? MedidaEmMetros(FamilyInstance instancia, BuiltInParameter parametro)
        {
            var encontrado = instancia.get_Parameter(parametro);
            if (encontrado == null || !encontrado.HasValue)
                encontrado = instancia.Symbol?.get_Parameter(parametro);
            if (encontrado == null || !encontrado.HasValue || encontrado.StorageType != StorageType.Double)
                return null;

            return UnitUtils.ConvertFromInternalUnits(encontrado.AsDouble(), UnitTypeId.Meters);
        }
    }
}
