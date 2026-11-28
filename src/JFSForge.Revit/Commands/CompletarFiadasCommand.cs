using System.Text.Json;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Core.PrimeiraFiada.Completar;
using JFSForge.Revit.Application;
using JFSForge.Revit.Services.PrimeiraFiada;
using JFSForge.UI.Windows;

namespace JFSForge.Revit.Commands
{
    /// <summary>
    /// Completar fiadas (D19): a partir da 1ª e da 2ª fiada do modelo, apaga o que houver acima da 2ª e repete as fiadas até
    /// o topo de cada parede, alternando a 1ª e a 2ª; a sobra vira uma fiada especial (BLOCO11 ou altura do bloco de ajuste)
    /// na posição que o usuário escolhe na janela de cards (React, modal). Um Ctrl+Z desfaz.
    /// Mensagens: janela → "pronto" | "confirmar" (escolhas) | "cancelar"; Revit → "carregar" | "erro".
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    internal class CompletarFiadasCommand : IExternalCommand
    {
        private const string Titulo = "Completar fiadas";

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            if (!ControleExpiracao.EstaValido())
            {
                TaskDialog.Show("JFS Forge - Versão Expirada", ControleExpiracao.ObterMensagemExpiracao());
                return Result.Failed;
            }

            var documentoDaInterface = commandData.Application.ActiveUIDocument;
            var documento = documentoDaInterface.Document;

            var paredesSelecionadas = SelecaoDeParedesEstruturais.Obter(documentoDaInterface, Titulo, "Selecione as paredes para completar as fiadas");
            if (paredesSelecionadas == null)
                return Result.Cancelled;

            var configuracao = RepositorioDeConfiguracao.Carregar(documento).Configuracao;
            var paredes = ParedesDoComando.Ler(documento, paredesSelecionadas, configuracao, Titulo);
            if (paredes == null)
                return Result.Cancelled;

            // Só paredes com a 1ª e a 2ª fiada: as outras ficam de fora, com aviso no topo da janela.
            var primeira = paredes.BlocosDaFiada(1);
            var segunda = paredes.BlocosDaFiada(2);
            var semAsDuas = paredes.Processadas
                .Where(parede => !primeira.PorParede.ContainsKey(parede.Eixo.Id) || !segunda.PorParede.ContainsKey(parede.Eixo.Id))
                .Select(parede => parede.Eixo.Id)
                .ToHashSet();
            foreach (var paredeId in semAsDuas)
                paredes.Avisos.Add($"Parede {paredeId}: não tem a 1ª e a 2ª fiada — lance as duas antes. Ignorada.");
            paredes.TornarVizinhas(semAsDuas);

            var juntaCm = paredes.Processadas.Select(parede => configuracao.LinhaPorEspessura(parede.Eixo.EspessuraCm)?.JuntaCm).FirstOrDefault(junta => junta != null) ?? 1;
            var alturas = paredes.Processadas.ToDictionary(parede => parede.Eixo.Id, AlturaDaParedeCm);
            var grupos = AgrupamentoPorAltura.Agrupar(alturas, configuracao, juntaCm);

            // Janela de cards: o usuário escolhe onde entra a fiada especial de cada altura.
            var escolhas = PerguntarNaJanela(documento, paredes, grupos, configuracao.AlturaDaFiadaCm);
            if (escolhas == null || grupos.Count == 0)
                return Result.Cancelled;

            // Fiadas acima da 2ª: apagadas e refeitas (sempre alternando a 1ª e a 2ª).
            var idsProcessados = paredes.IdsProcessados;
            var idsDaPrimeiraEDaSegunda = primeira.Todos.Concat(segunda.Todos).Select(bloco => bloco.Identificador).ToHashSet();
            var acimaDaSegunda = paredes.BlocosDeTodasAsFiadas().DasParedes(idsProcessados)
                .Where(bloco => !idsDaPrimeiraEDaSegunda.Contains(bloco.Identificador))
                .ToList();

            if (acimaDaSegunda.Count > 0 && !ConfirmarApagar(acimaDaSegunda.Count))
                return Result.Cancelled;

            var criados = 0;
            var avisos = new List<string>();
            using (var transacao = new Transaction(documento, Titulo))
            {
                transacao.Start();
                paredes.Apagar(acimaDaSegunda);

                foreach (var grupo in grupos)
                {
                    var fiadas = grupo.Calculo.Fiadas(escolhas.TryGetValue(grupo.Id, out var posicao) ? posicao : grupo.Calculo.PosicaoSugerida);
                    foreach (var paredeId in grupo.Paredes)
                    {
                        var resultado = CopiadorDeFiadas.Copiar(documento, paredeId,
                            IdsDosBlocos(primeira, paredeId), IdsDosBlocos(segunda, paredeId), fiadas, configuracao.AlturaDaFiadaCm);
                        criados += resultado.BlocosCriados;
                        avisos.AddRange(resultado.Avisos);
                    }

                    if (grupo.Calculo.Problema != null)
                        avisos.Add($"Paredes de {grupo.AlturaCm:0.#} cm: {grupo.Calculo.Problema}");
                }

                transacao.Commit();
            }

            var texto = $"Blocos criados: {criados}" + (acimaDaSegunda.Count > 0 ? $" (apagados antes: {acimaDaSegunda.Count})" : "");
            if (avisos.Count > 0)
                texto += "\n\n" + string.Join("\n", avisos);
            texto += "\n\nPara desfazer tudo: Ctrl+Z (uma vez).";
            TaskDialog.Show(Titulo, texto);
            return Result.Succeeded;
        }

        private static double AlturaDaParedeCm(ParedeLida parede)
        {
            var caixa = parede.Parede.get_BoundingBox(null);
            return caixa == null ? 0 : LeitorDeParedes.EmCentimetros(caixa.Max.Z) - parede.CotaDaBaseCm;
        }

        private static List<ElementId> IdsDosBlocos(BlocosLidos blocos, string paredeId)
            => blocos.PorParede.TryGetValue(paredeId, out var daParede)
                ? daParede.Select(bloco => new ElementId(long.Parse(bloco.Identificador))).ToList()
                : new List<ElementId>();

        private static bool ConfirmarApagar(int quantidade)
        {
            var confirmacao = new TaskDialog(Titulo)
            {
                MainInstruction = $"Apagar {quantidade} bloco(s) acima da 2ª fiada?",
                MainContent = "As fiadas acima da 2ª são refeitas a partir da 1ª e da 2ª, sempre alternando as duas.\nPara desfazer: Ctrl+Z.",
                CommonButtons = TaskDialogCommonButtons.Yes | TaskDialogCommonButtons.No,
                DefaultButton = TaskDialogResult.No,
            };
            return confirmacao.Show() == TaskDialogResult.Yes;
        }

        /// <summary>Abre a janela de cards (modal) e devolve a fiada especial escolhida por card, ou null se cancelou.</summary>
        private static Dictionary<string, int?>? PerguntarNaJanela(Document documento, ParedesDoComando paredes, IReadOnlyList<GrupoDeAltura> grupos, double alturaDaFiadaCm)
        {
            Dictionary<string, int?>? escolhas = null;
            var janela = new ReactWindow("index.html#/completar-fiadas", largura: 960, altura: 760, tamanhoFixo: false);
            var processadasPorId = paredes.ProcessadasPorId;

            janela.MensagemRecebida += mensagemJson =>
            {
                using var mensagem = JsonDocument.Parse(mensagemJson);
                var raiz = mensagem.RootElement;

                switch (raiz.GetProperty("tipo").GetString())
                {
                    case "pronto":
                        janela.EnviarMensagemParaReact(new
                        {
                            tipo = "carregar",
                            nomeDoProjeto = documento.Title,
                            alturaDaFiadaCm,
                            avisos = paredes.Avisos,
                            cards = grupos.Select(grupo => new
                            {
                                grupo.Id,
                                grupo.AlturaCm,
                                Paredes = grupo.Paredes.Select(id => new { Id = id, Nome = id }).ToList(),
                                grupo.Calculo.FiadasInteiras,
                                grupo.Calculo.SobraCm,
                                Especial = grupo.Calculo.Especial == null ? null : new { grupo.Calculo.Especial.AlturaDoBlocoCm, grupo.Calculo.Especial.EhBlocoDe11 },
                                grupo.Calculo.Problema,
                                Posicoes = grupo.Calculo.PosicoesDaEspecial,
                                grupo.Calculo.PosicaoSugerida,
                                TemAberturas = grupo.Paredes.Any(id => processadasPorId[id].Eixo.Aberturas.Count > 0),
                            }).ToList(),
                        });
                        break;

                    case "confirmar":
                        escolhas = raiz.GetProperty("escolhas").EnumerateObject()
                            .ToDictionary(escolha => escolha.Name, escolha => escolha.Value.ValueKind == JsonValueKind.Number ? escolha.Value.GetInt32() : (int?)null);
                        janela.Close();
                        break;

                    case "cancelar":
                        janela.Close();
                        break;
                }
            };

            janela.ShowDialog();
            return escolhas;
        }
    }
}
