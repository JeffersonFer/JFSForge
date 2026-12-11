using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using Autodesk.Revit.DB;
using JFSForge.Core.Fluxo;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Geometria;
using JFSForge.Revit.Domain;
using JFSForge.Revit.Services.ArmadorDeParedes;
using JFSForge.Revit.Services.Elevacoes;
using JFSForge.Revit.Services.Fluxo;
using JFSForge.Revit.Services.PrimeiraFiada;

namespace JFSForge.Revit.Services.Desenvolvedor
{
    /// <summary>
    /// Ferramenta de desenvolvedor (Acompanhar › Desenvolvedor): grava num JSON tudo o que está em volta de uma parede,
    /// para o usuário levar os dados à conversa de desenvolvimento e apontar o que melhorar. Só lê, não muda o modelo.
    /// Posições no sistema da parede, em cm: s = ao longo do eixo (0 no início), d = afastamento do eixo (positivo à
    /// esquerda de quem anda do início para o fim), z = acima da base da parede. Parâmetros de tipo vão uma vez só, em "tipos".
    /// </summary>
    internal static class LeituraDaParede
    {
        /// <summary>Quanto em volta da caixa da parede entra na leitura (pega nós, vizinhas e o que passou do limite).</summary>
        private const double MargemCm = 30;

        /// <summary>Folga para dizer que o elemento está na faixa da parede (dentro da espessura e do comprimento).</summary>
        private const double FolgaDaFaixaCm = 2;

        private static readonly JsonSerializerOptions Json = new()
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        public static string Pasta => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "JFSForge", "Leituras");

        /// <returns>O caminho do arquivo gravado e um resumo curto para a janela.</returns>
        public static (string Arquivo, string Resumo) Gravar(Document documento, Wall parede)
        {
            var configuracao = RepositorioDeConfiguracao.Carregar(documento).Configuracao;
            var (leitura, nome, resumoPorClasse) = Montar(documento, parede, configuracao, DonoDoAco.PorDono(documento), new Dictionary<string, object>());

            Directory.CreateDirectory(Pasta);
            var arquivo = Path.Combine(Pasta, $"parede-{NomeDeArquivo(nome)}-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            File.WriteAllText(arquivo, JsonSerializer.Serialize(leitura, Json));

            var resumo = string.Join(", ", resumoPorClasse.Select(p => $"{p.Value} {p.Key}"));
            return (arquivo, $"{nome}: {resumo}.");
        }

        /// <summary>
        /// Várias paredes num arquivo só (um projeto inteiro, para reproduzir os passos): uma leitura completa por parede,
        /// igual à de uma parede só, mais a configuração inteira. Os tipos vão uma vez só para o arquivo todo.
        /// </summary>
        public static (string Arquivo, string Resumo) GravarVarias(Document documento, IReadOnlyList<Wall> paredes)
        {
            var configuracao = RepositorioDeConfiguracao.Carregar(documento).Configuracao;
            var porDono = DonoDoAco.PorDono(documento);
            var tipos = new Dictionary<string, object>();
            var leituras = new List<object>();
            var falhas = new List<string>();
            foreach (var parede in paredes)
            {
                try
                {
                    leituras.Add(Montar(documento, parede, configuracao, porDono, tipos, comTipos: false).Leitura);
                }
                catch (Exception erro)
                {
                    falhas.Add($"{NomesDasParedes.De(documento, parede.Id)}: {erro.Message}");
                }
            }

            var projeto = new
            {
                lidaEm = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"),
                projeto = documento.Title,
                quantidadeDeParedes = leituras.Count,
                falhas,
                configuracao,
                paredes = leituras,
                tipos,
            };

            Directory.CreateDirectory(Pasta);
            var arquivo = Path.Combine(Pasta, $"projeto-{NomeDeArquivo(documento.Title)}-{leituras.Count}-paredes-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            File.WriteAllText(arquivo, JsonSerializer.Serialize(projeto, Json));
            return (arquivo, $"{leituras.Count} paredes lidas" + (falhas.Count > 0 ? $", {falhas.Count} com falha (ver \"falhas\" no arquivo)." : "."));
        }

        private static (object Leitura, string Nome, Dictionary<string, int> Resumo) Montar(
            Document documento, Wall parede, ConfiguracaoPrimeiraFiada configuracao, Dictionary<string, List<FamilyInstance>> porDono,
            Dictionary<string, object> tipos, bool comTipos = true)
        {
            var nome = NomesDasParedes.De(documento, parede.Id);
            var avisosDaLeitura = new List<string>();
            var lida = LeitorDeParedes.Ler(parede, avisosDaLeitura);

            var elementos = ElementosEmVolta(documento, parede).ToList();
            var lidos = elementos
                .Select(elemento => Elemento(documento, elemento, lida, configuracao.AlturaDaFiadaCm, tipos))
                .OrderBy(e => e.Classe).ThenBy(e => e.Fiada ?? 0).ThenBy(e => e.Posicao?.S ?? 0)
                .ToList();

            var fluxo = RepositorioDoFluxo.Carregar(documento).Etapas(parede.UniqueId);
            var leitura = new
            {
                lidaEm = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"),
                projeto = documento.Title,
                parede = new
                {
                    id = parede.Id.Value,
                    parede.UniqueId,
                    elevacao = nome,
                    tipo = parede.WallType.Name,
                    grupo = Grupo(documento, parede),
                    eixo = lida == null ? null : new
                    {
                        inicio = Ponto(lida.Eixo.Inicio),
                        fim = Ponto(lida.Eixo.Fim),
                        comprimentoCm = Arredondar(lida.Eixo.ComprimentoCm),
                        espessuraCm = lida.Eixo.EspessuraCm,
                        cotaDaBaseCm = Arredondar(lida.CotaDaBaseCm),
                        alturaCm = Arredondar(MedidasDoCompletar.AlturaDaParedeCm(lida)),
                        linhaDeBlocos = configuracao.LinhaPorEspessura(lida.Eixo.EspessuraCm)?.Id,
                    },
                    aberturasComoAModulacaoVe = lida?.Eixo.Aberturas.Select(a => new
                    {
                        a.Id, tipo = a.Tipo.ToString(),
                        inicioCm = Arredondar(a.InicioCm), fimCm = Arredondar(a.FimCm),
                        baseCm = Arredondar(a.BaseCm), topoCm = Arredondar(a.TopoCm),
                    }),
                    avisosDaLeitura,
                    parametros = Parametros(parede),
                },
                fluxo = new
                {
                    feitas = fluxo.Select(FluxoDaParede.Nome),
                    pendentes = FluxoDaParede.Pendentes(fluxo).Select(FluxoDaParede.Nome),
                },
                avisosNaColmeia = AvisosDasParedes.Do(documento).Where(a => a.ParedeId == parede.Id.Value)
                    .Select(a => new { tipo = a.Tipo.ToString(), a.Motivo }),
                acoMarcadoComEstaParede = porDono.TryGetValue(parede.UniqueId, out var acos) ? acos.Count : 0,
                configuracao = new
                {
                    configuracao.AlturaDaFiadaCm,
                    aberturas = configuracao.Aberturas,
                },
                resumo = lidos.GroupBy(e => e.Classe).ToDictionary(g => g.Key, g => g.Count()),
                elementos = lidos,
                tipos = comTipos ? tipos : null,
            };

            return (leitura, nome, leitura.resumo);
        }

        /// <summary>Elementos de modelo cuja caixa cruza a caixa da parede + margem (a própria parede fica de fora).</summary>
        private static IEnumerable<Element> ElementosEmVolta(Document documento, Wall parede)
        {
            var caixa = parede.get_BoundingBox(null);
            if (caixa == null)
                return Enumerable.Empty<Element>();
            var margem = LeitorDeParedes.EmUnidadesInternas(MargemCm);
            var folga = new XYZ(margem, margem, margem);
            return new FilteredElementCollector(documento)
                .WhereElementIsNotElementType()
                .WherePasses(new BoundingBoxIntersectsFilter(new Outline(caixa.Min - folga, caixa.Max + folga)))
                .Where(e => e.Id != parede.Id && e.Category?.CategoryType == CategoryType.Model && e is not Group);
        }

        private sealed record PosicaoNaParede(double S, double D, double Z);

        private sealed record ElementoLido(
            long Id, string Classe, string Categoria, string? Familia, string? Tipo, string? ComentarioDoTipo, long? TipoId,
            int? Fiada, bool? NaFaixaDaParede, PosicaoNaParede? Posicao, object? Extensao, double? AnguloComAParedeGraus,
            bool? Espelhado, string? DonoDoAco, string? Grupo, long? Hospedeiro, Dictionary<string, string> Parametros);

        private static ElementoLido Elemento(Document documento, Element elemento, ParedeLida? parede, double alturaDaFiadaCm,
                                             Dictionary<string, object> tipos)
        {
            var tipo = documento.GetElement(elemento.GetTypeId()) as ElementType;
            if (tipo != null && !tipos.ContainsKey(tipo.Id.Value.ToString()))
                tipos[tipo.Id.Value.ToString()] = new { familia = tipo.FamilyName, tipo = tipo.Name, parametros = Parametros(tipo) };

            var instancia = elemento as FamilyInstance;
            var origem = Origem(elemento);
            var posicao = parede == null || origem == null ? null : NaParede(parede, origem);
            var classe = Classe(elemento);

            return new ElementoLido(
                elemento.Id.Value,
                classe,
                elemento.Category?.Name ?? "",
                tipo?.FamilyName,
                tipo?.Name,
                tipo?.get_Parameter(BuiltInParameter.ALL_MODEL_TYPE_COMMENTS)?.AsString(),
                tipo?.Id.Value,
                classe == "bloco" && posicao != null ? (int)Math.Round(posicao.Z / alturaDaFiadaCm) + 1 : null,
                parede == null || posicao == null ? null : NaFaixa(parede, posicao),
                posicao,
                parede == null ? null : Extensao(elemento, parede),
                parede == null || instancia == null ? null : Angulo(instancia, parede),
                instancia?.Mirrored,
                instancia == null ? null : DonoDoAco.Dono(instancia),
                Grupo(documento, elemento),
                instancia?.Host?.Id.Value,
                Parametros(elemento));
        }

        private static string Classe(Element elemento) => elemento switch
        {
            Wall => "parede vizinha",
            _ when RevitElementoIdentificador.IsBloco(elemento) => "bloco",
            FamilyInstance instancia when ParametrosDoAco.EhAcoHorizontal(instancia) => "aço horizontal",
            _ when RevitElementoIdentificador.IsGrauteHorizontal(elemento) => "graute horizontal",
            _ when elemento.Category?.Id.Value == (long)BuiltInCategory.OST_Doors => "porta",
            _ when elemento.Category?.Id.Value == (long)BuiltInCategory.OST_Windows => "janela",
            _ => "outro",
        };

        /// <summary>Ponto de inserção; para curvas (paredes, vigas), o início; sem localização, o centro da caixa.</summary>
        private static XYZ? Origem(Element elemento) => elemento.Location switch
        {
            LocationPoint ponto => ponto.Point,
            LocationCurve curva => curva.Curve.GetEndPoint(0),
            _ => elemento.get_BoundingBox(null) is { } caixa ? (caixa.Min + caixa.Max) / 2 : null,
        };

        private static PosicaoNaParede NaParede(ParedeLida parede, XYZ ponto)
        {
            var p = new Vetor2(LeitorDeParedes.EmCentimetros(ponto.X), LeitorDeParedes.EmCentimetros(ponto.Y));
            var direcao = parede.Eixo.Direcao;
            var esquerda = new Vetor2(-direcao.Y, direcao.X);
            return new PosicaoNaParede(
                Arredondar(parede.Eixo.PosicaoDe(p)),
                Arredondar((p - parede.Eixo.Inicio).Ponto(esquerda)),
                Arredondar(LeitorDeParedes.EmCentimetros(ponto.Z) - parede.CotaDaBaseCm));
        }

        private static bool NaFaixa(ParedeLida parede, PosicaoNaParede posicao) =>
            Math.Abs(posicao.D) <= parede.Eixo.EspessuraCm / 2 + FolgaDaFaixaCm
            && posicao.S >= -FolgaDaFaixaCm && posicao.S <= parede.Eixo.ComprimentoCm + FolgaDaFaixaCm;

        /// <summary>Até onde a caixa do elemento vai no sistema da parede (s e z mínimos e máximos).</summary>
        private static object? Extensao(Element elemento, ParedeLida parede)
        {
            var caixa = elemento.get_BoundingBox(null);
            if (caixa == null)
                return null;
            var cantos = new[] { caixa.Min.X, caixa.Max.X }
                .SelectMany(x => new[] { caixa.Min.Y, caixa.Max.Y }.Select(y => NaParede(parede, new XYZ(x, y, caixa.Min.Z))))
                .ToList();
            return new
            {
                sMin = cantos.Min(c => c.S), sMax = cantos.Max(c => c.S),
                zMin = cantos[0].Z, zMax = Arredondar(LeitorDeParedes.EmCentimetros(caixa.Max.Z) - parede.CotaDaBaseCm),
            };
        }

        /// <summary>Ângulo do eixo X da família com a direção da parede (0 = alinhado, 180 = invertido).</summary>
        private static double Angulo(FamilyInstance instancia, ParedeLida parede)
        {
            var x = instancia.GetTransform().BasisX;
            var direcao = parede.Eixo.Direcao;
            var angulo = Math.Atan2(direcao.X * x.Y - direcao.Y * x.X, direcao.X * x.X + direcao.Y * x.Y) * 180 / Math.PI;
            return Arredondar(angulo);
        }

        private static string? Grupo(Document documento, Element elemento) =>
            elemento.GroupId == ElementId.InvalidElementId ? null : documento.GetElement(elemento.GroupId)?.Name;

        /// <summary>Parâmetros com valor, como o Revit mostra (com unidade); repetidos pelo nome ficam com o Id no fim.</summary>
        private static Dictionary<string, string> Parametros(Element elemento)
        {
            var parametros = new Dictionary<string, string>();
            foreach (Parameter parametro in elemento.Parameters)
            {
                var valor = parametro.StorageType == StorageType.String ? parametro.AsString() : parametro.AsValueString();
                if (string.IsNullOrWhiteSpace(valor))
                    continue;
                var chave = parametro.Definition.Name;
                if (parametros.ContainsKey(chave))
                    chave += $" #{parametro.Id.Value}";
                parametros[chave] = valor;
            }
            return parametros.OrderBy(p => p.Key, StringComparer.CurrentCulture).ToDictionary(p => p.Key, p => p.Value);
        }

        private static object Ponto(Vetor2 p) => new { x = Arredondar(p.X), y = Arredondar(p.Y) };

        private static double Arredondar(double valor) => Math.Round(valor, 2);

        private static string NomeDeArquivo(string nome) =>
            string.Concat(nome.Select(c => Path.GetInvalidFileNameChars().Contains(c) || c == ' ' ? '-' : c));
    }
}
