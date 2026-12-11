using Autodesk.Revit.DB;
using JFSForge.Core.PrimeiraFiada.Aberturas;
using JFSForge.Core.PrimeiraFiada.Nos;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>
    /// Lê as portas e janelas hospedadas numa parede (D17) e as converte para o Core: batentes no eixo do núcleo e altura
    /// a partir da base da parede. Mede como o CompatibilizadorBlocos recorta: vão centrado no ponto de inserção, largura
    /// e altura do tipo (DOOR_WIDTH/HEIGHT, WINDOW_WIDTH/HEIGHT), a partir da cota do ponto de inserção.
    /// </summary>
    internal static class LeitorDeAberturas
    {
        public static List<AberturaNaParede> Ler(Wall parede, EixoDeParede eixo, double cotaDaBaseDaParedeCm, List<string> avisos)
        {
            var documento = parede.Document;
            var aberturas = new List<AberturaNaParede>();

            var idsHospedados = parede.FindInserts(addRectOpenings: false, includeShadows: false,
                                                   includeEmbeddedWalls: false, includeSharedEmbeddedInserts: false);

            foreach (var id in idsHospedados)
            {
                if (documento.GetElement(id) is not FamilyInstance instancia)
                    continue;

                var tipo = TipoDaInstancia(instancia);
                if (tipo == null)
                    continue;

                var abertura = Converter(instancia, tipo.Value, eixo, cotaDaBaseDaParedeCm, avisos);
                if (abertura != null)
                    aberturas.Add(abertura);
            }

            return aberturas;
        }

        private static TipoDeAbertura? TipoDaInstancia(FamilyInstance instancia)
        {
            var categoria = instancia.Category?.BuiltInCategory;
            return categoria switch
            {
                BuiltInCategory.OST_Doors => TipoDeAbertura.Porta,
                BuiltInCategory.OST_Windows => TipoDeAbertura.Janela,
                _ => null
            };
        }

        private static AberturaNaParede? Converter(FamilyInstance instancia, TipoDeAbertura tipo, EixoDeParede eixo, double cotaDaBaseDaParedeCm, List<string> avisos)
        {
            var nome = $"{tipo} {instancia.Id.Value} ({instancia.Symbol.FamilyName}: {instancia.Symbol.Name}) na parede {eixo.Nome}";

            var (parametroDaLargura, parametroDaAltura) = tipo == TipoDeAbertura.Porta
                ? (BuiltInParameter.DOOR_WIDTH, BuiltInParameter.DOOR_HEIGHT)
                : (BuiltInParameter.WINDOW_WIDTH, BuiltInParameter.WINDOW_HEIGHT);

            var larguraCm = PrimeiraMedida(instancia, parametroDaLargura, NomesDaLargura);
            var alturaCm = PrimeiraMedida(instancia, parametroDaAltura, NomesDaAltura);

            if (larguraCm is not > 0 || alturaCm is not > 0)
            {
                avisos.Add($"{nome}: largura ou altura não encontrada; ignorada. Medidas da família: {MedidasDisponiveis(instancia)}.");
                return null;
            }

            if (instancia.Location is not LocationPoint pontoDeInsercao)
            {
                avisos.Add($"{nome}: sem ponto de inserção; ignorada.");
                return null;
            }

            var ponto = pontoDeInsercao.Point;
            var centroNoEixo = eixo.PosicaoDe(new Core.PrimeiraFiada.Geometria.Vetor2(
                LeitorDeParedes.EmCentimetros(ponto.X), LeitorDeParedes.EmCentimetros(ponto.Y)));
            var baseCm = LeitorDeParedes.EmCentimetros(ponto.Z) - cotaDaBaseDaParedeCm;

            var inicio = centroNoEixo - larguraCm.Value / 2;
            var fim = centroNoEixo + larguraCm.Value / 2;

            if (inicio < -0.5 || fim > eixo.ComprimentoCm + 0.5)
                avisos.Add($"{nome}: o vão passa do fim da parede (batentes {inicio:0.#} e {fim:0.#}, parede com {eixo.ComprimentoCm:0.#} cm).");

            return new AberturaNaParede(instancia.Id.Value.ToString(), tipo, inicio, fim, baseCm, baseCm + alturaCm.Value);
        }

        /// <summary>
        /// Nomes procurados, em ordem, quando a família não usa os parâmetros padrão de porta/janela. Família nova com outro
        /// nome? Acrescente aqui.
        /// </summary>
        private static readonly string[] NomesDaLargura = { "Largura bruta", "Largura do vão", "Largura", "Rough Width", "Width" };
        private static readonly string[] NomesDaAltura = { "Altura bruta", "Altura do vão", "Altura", "Rough Height", "Height" };

        /// <summary>Primeira medida positiva: parâmetro padrão, depois os nomes, na instância e depois no tipo (em cm).</summary>
        private static double? PrimeiraMedida(FamilyInstance instancia, BuiltInParameter parametroPadrao, IEnumerable<string> nomes)
        {
            var candidatos = new List<Parameter?> { instancia.get_Parameter(parametroPadrao), instancia.Symbol.get_Parameter(parametroPadrao) };
            foreach (var nomeDoParametro in nomes)
            {
                candidatos.Add(instancia.LookupParameter(nomeDoParametro));
                candidatos.Add(instancia.Symbol.LookupParameter(nomeDoParametro));
            }

            return candidatos
                .Where(parametro => parametro is { HasValue: true, StorageType: StorageType.Double })
                .Select(parametro => LeitorDeParedes.EmCentimetros(parametro!.AsDouble()))
                .Cast<double?>()
                .FirstOrDefault(valor => valor > 0);
        }

        /// <summary>Parâmetros de comprimento da instância e do tipo, para o aviso (ex.: "Largura bruta = 90").</summary>
        private static string MedidasDisponiveis(FamilyInstance instancia)
        {
            var medidas = instancia.Parameters.Cast<Parameter>().Concat(instancia.Symbol.Parameters.Cast<Parameter>())
                .Where(parametro => parametro.HasValue && parametro.StorageType == StorageType.Double
                                    && parametro.Definition.GetDataType() == SpecTypeId.Length)
                .Select(parametro => $"{parametro.Definition.Name} = {LeitorDeParedes.EmCentimetros(parametro.AsDouble()):0.#}")
                .Distinct()
                .ToList();

            return medidas.Count == 0 ? "nenhuma" : string.Join("; ", medidas);
        }
    }
}
