using System.IO;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;
using JFSForge.Core.PrimeiraFiada.Configuracao;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>De onde veio a configuração em uso.</summary>
    internal enum OrigemDaConfiguracao
    {
        Projeto,
        MeuPadrao,
        Fabrica,
    }

    internal sealed record ConfiguracaoCarregada(ConfiguracaoPrimeiraFiada Configuracao, OrigemDaConfiguracao Origem, IReadOnlyList<string> Avisos);

    /// <summary>
    /// Leitura e gravação da configuração da 1ª fiada nas duas camadas do D9, com prioridade projeto → meu padrão → fábrica:
    /// <list type="bullet">
    /// <item><b>Projeto</b>: JSON em Extensible Storage num elemento de dados (DataStorage) do .rvt — viaja com o arquivo.</item>
    /// <item><b>Meu padrão</b>: JSON em %APPDATA%\JFSForge\primeira-fiada.json — por usuário.</item>
    /// </list>
    /// O formato (versão, opções novas com valor de fábrica) é do Core (<see cref="ConfiguracaoSerializador"/>).
    /// </summary>
    internal static class RepositorioDeConfiguracao
    {
        /// <summary>GUID fixo do esquema. NUNCA mudar: é como o Revit acha a configuração gravada nos projetos.</summary>
        private static readonly Guid GuidDoEsquema = new("6F1A2B3C-4D5E-4F60-8A71-92B3C4D5E6F7");

        private const string NomeDoEsquema = "JFSForgeConfiguracaoPrimeiraFiada";
        private const string CampoDoJson = "Json";

        public static string CaminhoDoMeuPadrao => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "JFSForge", "primeira-fiada.json");

        /// <summary>A configuração em uso no documento: a do projeto; se não houver, o meu padrão; se não houver, a de fábrica.</summary>
        public static ConfiguracaoCarregada Carregar(Document documento)
        {
            var doProjeto = JsonDoProjeto(documento);
            if (doProjeto != null)
            {
                var leitura = ConfiguracaoSerializador.DeJson(doProjeto);
                return new ConfiguracaoCarregada(leitura.Configuracao, OrigemDaConfiguracao.Projeto, leitura.Avisos);
            }

            var doMeuPadrao = JsonDoMeuPadrao();
            if (doMeuPadrao != null)
            {
                var leitura = ConfiguracaoSerializador.DeJson(doMeuPadrao);
                return new ConfiguracaoCarregada(leitura.Configuracao, OrigemDaConfiguracao.MeuPadrao, leitura.Avisos);
            }

            return new ConfiguracaoCarregada(ConfiguracaoPrimeiraFiada.Fabrica(), OrigemDaConfiguracao.Fabrica, Array.Empty<string>());
        }

        /// <summary>Grava no projeto (abre a própria transação).</summary>
        public static void SalvarNoProjeto(Document documento, ConfiguracaoPrimeiraFiada configuracao)
        {
            var json = ConfiguracaoSerializador.ParaJson(configuracao);

            using var transacao = new Transaction(documento, "Salvar configuração da 1ª fiada");
            transacao.Start();

            var esquema = Esquema();
            var elementoDeDados = ElementoDeDados(documento, esquema) ?? DataStorage.Create(documento);
            var entidade = new Entity(esquema);
            entidade.Set(CampoDoJson, json);
            elementoDeDados.SetEntity(entidade);

            transacao.Commit();
        }

        /// <summary>Tira a configuração do projeto (ele volta a usar o meu padrão ou a fábrica). Abre a própria transação.</summary>
        public static bool RemoverDoProjeto(Document documento)
        {
            var esquema = Schema.Lookup(GuidDoEsquema);
            if (esquema == null)
                return false;

            var elementoDeDados = ElementoDeDados(documento, esquema);
            if (elementoDeDados == null)
                return false;

            using var transacao = new Transaction(documento, "Remover configuração da 1ª fiada do projeto");
            transacao.Start();
            documento.Delete(elementoDeDados.Id);
            transacao.Commit();
            return true;
        }

        public static void SalvarComoMeuPadrao(ConfiguracaoPrimeiraFiada configuracao)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CaminhoDoMeuPadrao)!);
            File.WriteAllText(CaminhoDoMeuPadrao, ConfiguracaoSerializador.ParaJson(configuracao));
        }

        public static bool ProjetoTemConfiguracao(Document documento) => JsonDoProjeto(documento) != null;

        public static bool ExisteMeuPadrao() => File.Exists(CaminhoDoMeuPadrao);

        private static string? JsonDoProjeto(Document documento)
        {
            var esquema = Schema.Lookup(GuidDoEsquema);
            if (esquema == null)
                return null;

            var entidade = ElementoDeDados(documento, esquema)?.GetEntity(esquema);
            return entidade != null && entidade.IsValid() ? entidade.Get<string>(CampoDoJson) : null;
        }

        private static string? JsonDoMeuPadrao()
        {
            try
            {
                return File.Exists(CaminhoDoMeuPadrao) ? File.ReadAllText(CaminhoDoMeuPadrao) : null;
            }
            catch (IOException)
            {
                return null;
            }
        }

        private static DataStorage? ElementoDeDados(Document documento, Schema esquema)
            => new FilteredElementCollector(documento)
                .OfClass(typeof(DataStorage))
                .Cast<DataStorage>()
                .FirstOrDefault(elemento => elemento.GetEntity(esquema).IsValid());

        /// <summary>
        /// Esquema do Extensible Storage. Leitura e escrita públicas: não depende do VendorId do .addin instalado
        /// (a marca de dono dos blocos, etapa 7, é que vai usar acesso de fornecedor).
        /// </summary>
        private static Schema Esquema()
        {
            var existente = Schema.Lookup(GuidDoEsquema);
            if (existente != null)
                return existente;

            var construtor = new SchemaBuilder(GuidDoEsquema);
            construtor.SetSchemaName(NomeDoEsquema);
            construtor.SetReadAccessLevel(AccessLevel.Public);
            construtor.SetWriteAccessLevel(AccessLevel.Public);
            construtor.SetDocumentation("Configuração da 1ª fiada do JFS Forge (JSON).");
            construtor.AddSimpleField(CampoDoJson, typeof(string));
            return construtor.Finish();
        }
    }
}
