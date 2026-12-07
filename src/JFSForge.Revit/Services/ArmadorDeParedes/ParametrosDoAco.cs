using Autodesk.Revit.DB;

namespace JFSForge.Revit.Services.ArmadorDeParedes
{
    /// <summary>
    /// Nomes dos parâmetros da família de aço horizontal (GRAUTE HORIZONTAL) e dos blocos que o Armador lê e escreve.
    /// Um lugar só: se a família mudar um nome, muda aqui.
    /// </summary>
    internal static class ParametrosDoAco
    {
        /// <summary>Comentário de tipo que identifica o aço horizontal (Framing Estrutural).</summary>
        public const string ComentarioDoTipo = "Graute Horizontal";

        // ===== Comprimento: a partir do ponto de inserção, A para −Hand e B para +Hand =====
        public const string CompA = "COMPA";
        public const string CompB = "COMPB";
        public const string CobrimentoA = "COBRIMENTO_A";
        public const string CobrimentoB = "COBRIMENTO_B";
        public const string RebaixoA = "REBAIXOA";
        public const string RebaixoB = "REBAIXOB";

        // ===== Dobras (Sim/Não) e comprimento da dobra (fórmula, só leitura) =====
        public const string Dobra10A = "DOBRA_10_A";
        public const string Dobra10B = "DOBRA_10_B";
        public const string Dobra35A = "DOBRA_35_A";
        public const string Dobra35B = "DOBRA_35_B";
        public const string Dobra35AU = "DOBRA_35_AU";
        public const string Dobra35BU = "DOBRA_35_BU";
        public static readonly string[] DobrasA = { Dobra10A, Dobra35A, Dobra35AU };
        public static readonly string[] DobrasB = { Dobra10B, Dobra35B, Dobra35BU };
        public const string DobraA = "dobraA";
        public const string DobraB = "dobraB";

        // ===== Emendas: transpasse ligado (Sim/Não) e quanto avança depois da emenda =====
        public const string TranspasseA = "TRANSPASSE_A";
        public const string TranspasseB = "TRANSPASSE_B";
        public const string TranspasseCompA = "TRANSPASSE COMPA";
        public const string TranspasseCompB = "TRANSPASSE COMPB";

        // ===== Detalhamento =====
        public const string Detalhamento = "DETALHAMENTO";
        public const string HDetalhe = "H_DETALHE";
        public const string ComprimentoRetoTruncado = "BARRA_COMPR_RETO_TRUNCADO";
        public const string BarraDupla = "Barra Dupla";

        // ===== Blocos =====
        /// <summary>Bloco canaleta (Sim/Não): marcado onde passa aço horizontal.</summary>
        public const string Canaleta = "SP_CANALETA";

        /// <summary>Aço horizontal: comentário de tipo <see cref="ComentarioDoTipo"/>.</summary>
        public static bool EhAcoHorizontal(FamilyInstance instancia)
        {
            var comentario = instancia.Symbol?.get_Parameter(BuiltInParameter.ALL_MODEL_TYPE_COMMENTS)?.AsString();
            return string.Equals(comentario?.Trim(), ComentarioDoTipo, StringComparison.OrdinalIgnoreCase);
        }

        public static void Definir(Element elemento, string nome, int valor)
        {
            if (elemento.LookupParameter(nome) is { IsReadOnly: false } parametro)
                parametro.Set(valor);
        }

        public static void Definir(Element elemento, string nome, double valor)
        {
            if (elemento.LookupParameter(nome) is { IsReadOnly: false } parametro)
                parametro.Set(valor);
        }

        public static int Inteiro(Element elemento, string nome) => elemento.LookupParameter(nome)?.AsInteger() ?? 0;

        /// <summary>
        /// Cota (absoluta) onde a família desenha o detalhamento da barra: a origem dela menos H_DETALHE — abaixo da
        /// referência do detalhamento, uma camada abaixo da outra (ver DetalhadorDeBarras). Null se a barra não é detalhada.
        /// </summary>
        public static double? CotaDoDetalhamento(FamilyInstance aco)
        {
            if (Inteiro(aco, Detalhamento) != 1 || aco.LookupParameter(HDetalhe) is not { StorageType: StorageType.Double } altura)
                return null;

            var origem = (aco.Location as LocationPoint)?.Point ?? aco.GetTransform().Origin;
            return origem.Z - altura.AsDouble();
        }

        /// <summary>Comprimento (cm) de um parâmetro de comprimento; 0 se não existe.</summary>
        public static double ComprimentoCm(Element elemento, string nome) =>
            elemento.LookupParameter(nome) is { StorageType: StorageType.Double } parametro ? Unidades.EmCm(parametro.AsDouble()) : 0;
    }

}
