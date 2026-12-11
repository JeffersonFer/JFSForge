using Autodesk.Revit.DB;
using JFSForge.Core.Niveis;

namespace JFSForge.Revit.Services.Niveis
{
    /// <summary>O que aplicar, além do parâmetro JFS_COTA_TOPO (que vai sempre).</summary>
    internal sealed record OpcoesDeAplicacao(bool Cotas, bool Filtros, bool Legenda);

    /// <summary>O que foi feito, os avisos, e a legenda desenhada (se foi).</summary>
    internal sealed record RelatorioDeAplicacao(List<string> Feito, List<string> Problemas, View? Legenda);

    /// <summary>
    /// Aplica tudo numa transação só: ou vai tudo, ou nada (uma etapa que falha desfaz as anteriores e a mensagem diz
    /// qual foi). Nada começa sem a legenda criada no projeto (<see cref="VistaDaLegenda"/>).
    /// </summary>
    internal static class AplicacaoDeNiveis
    {
        public static RelatorioDeAplicacao Aplicar(Document doc, View? vistaAtiva, ConfiguracaoDeNiveis config, OpcoesDeAplicacao opcoes)
        {
            var dados = RepositorioDeNiveis.Carregar(doc);
            var legenda = VistaDaLegenda.Encontrar(doc, config.Legenda, dados.Legenda);
            Validar(doc, vistaAtiva, config, opcoes, legenda);

            var niveis = LeitorDeNiveis.Ler(doc, config);
            if (niveis.Count == 0)
                throw new InvalidOperationException("Nenhum piso ou viga encontrado no modelo (vigas: Quadro estrutural com o Comentário de tipo configurado).");

            var cores = PaletaDeNiveis.Resolver(niveis, config);
            var feito = new List<string>();
            var problemas = new List<string>();
            dados.Configuracao = config;

            using var transacao = new Transaction(doc, "Níveis de pisos e vigas");
            transacao.Start();

            // O parâmetro vai sempre: é a cota que os filtros comparam e fica disponível em tabelas.
            var parametro = Etapa($"parâmetro {ParametroDeCotaDeTopo.Nome}", () =>
            {
                var id = ParametroDeCotaDeTopo.Garantir(doc);
                doc.Regenerate(); // o vínculo novo só aparece nos elementos depois de regenerar
                var semValor = ParametroDeCotaDeTopo.Gravar(doc, niveis);
                feito.Add($"{ParametroDeCotaDeTopo.Nome} gravado em {niveis.Sum(nivel => nivel.Elementos.Count) - semValor} elemento(s)");
                if (semValor > 0)
                    problemas.Add($"{semValor} elemento(s) não aceitaram o {ParametroDeCotaDeTopo.Nome} (em grupo ou somente leitura?).");
                return id;
            });

            if (opcoes.Filtros)
                Etapa("filtros", () =>
                {
                    var resultado = FiltrosDeNiveis.Aplicar(doc, niveis, cores, config.VistasDosFiltros, parametro);
                    feito.Add($"{niveis.Count} filtro(s) de nível no topo da lista de {resultado.Vistas} vista(s)"
                        + (resultado.Modelos > 0 ? $" e {resultado.Modelos} modelo(s) de vista" : ""));
                    if (resultado.Falhas.Count > 0)
                        problemas.Add($"Filtros não aplicados em {resultado.Falhas.Count} vista(s): {string.Join(" · ", resultado.Falhas.Take(6))}");
                    return true;
                });

            if (opcoes.Cotas)
                Etapa("cotas de nível", () =>
                {
                    var (criadas, falhas) = CotasDeNiveis.Cotar(doc, vistaAtiva!, dados);
                    feito.Add($"{criadas} cota(s) de nível na vista \"{vistaAtiva!.Name}\"");
                    problemas.AddRange(falhas);
                    return true;
                });

            if (opcoes.Legenda)
                Etapa("legenda", () =>
                {
                    LegendaDeNiveis.Desenhar(doc, legenda.Vista!, niveis, cores, config.Legenda, dados.Legenda);
                    feito.Add($"legenda \"{legenda.Nome}\" com {niveis.Count} nível(is)");
                    return true;
                });

            Etapa("gravar a configuração", () =>
            {
                RepositorioDeNiveis.Gravar(doc, dados);
                return true;
            });

            transacao.Commit();
            return new RelatorioDeAplicacao(feito, problemas, opcoes.Legenda ? legenda.Vista : null);
        }

        private static void Validar(Document doc, View? vistaAtiva, ConfiguracaoDeNiveis config, OpcoesDeAplicacao opcoes, SituacaoDaLegenda legenda)
        {
            if (doc.IsReadOnly)
                throw new InvalidOperationException("O projeto está somente leitura.");
            if (!legenda.Existe)
                throw new InvalidOperationException(legenda.Problema);
            if (opcoes.Cotas && !CotasDeNiveis.Aceita(vistaAtiva))
                throw new InvalidOperationException($"As cotas vão na vista ativa, que precisa ser uma planta (\"{vistaAtiva?.Name}\" não é).");
            if (opcoes.Filtros && !config.VistasDosFiltros.Alguma)
                throw new InvalidOperationException("Marque nas configurações em quais vistas os filtros entram (plantas, elevações, cortes ou 3D).");
        }

        /// <summary>Roda uma etapa; se falhar, a mensagem diz qual (a transação, não confirmada, desfaz tudo).</summary>
        private static T Etapa<T>(string nome, Func<T> acao)
        {
            try
            {
                return acao();
            }
            catch (Exception erro)
            {
                throw new InvalidOperationException($"Falhou na etapa \"{nome}\" (nada foi alterado no modelo): {erro.Message}", erro);
            }
        }
    }
}
