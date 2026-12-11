using System.Text.Json;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Revit.Services.Elevacoes;
using JFSForge.Core.PrimeiraFiada.Completar;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Revit.Application;
using JFSForge.Core.Fluxo;
using JFSForge.Revit.Services.Fluxo;
using JFSForge.Revit.Services.PrimeiraFiada;
using JFSForge.Revit.Services.Agrupador;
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
            // Uma parede por grupo (como 1ª e 2ª fiada): as outras recebem as fiadas de cima pela replicação no OK.
            if (paredesSelecionadas != null)
                paredesSelecionadas = PortaoDoAgrupador.ResolverParaFiadas(documentoDaInterface, paredesSelecionadas, Titulo);
            if (paredesSelecionadas == null)
                return Result.Cancelled;

            return Completar(commandData.Application, paredesSelecionadas, mostrarResultado: true, out _);
        }

        /// <summary>
        /// Completar sobre paredes já escolhidas: base do botão e da etapa do lote (que replica depois). Devolve as paredes
        /// completadas.
        /// </summary>
        internal static Result Completar(UIApplication aplicacao, List<Wall> paredesSelecionadas, bool mostrarResultado, out List<Wall> completadas)
        {
            completadas = new List<Wall>();
            var documentoDaInterface = aplicacao.ActiveUIDocument;
            var documento = documentoDaInterface.Document;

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
                paredes.Avisos.Add($"{NomesDasParedes.De(documento, paredeId)}: não tem a 1ª e a 2ª fiada — lance as duas antes. Ignorada.");
            paredes.TornarVizinhas(semAsDuas);

            var juntaCm = MedidasDoCompletar.JuntaCm(paredes.Processadas, configuracao);
            var alturas = paredes.Processadas.ToDictionary(parede => parede.Eixo.Id, MedidasDoCompletar.AlturaDaParedeCm);
            var grupos = AgrupamentoPorAltura.Agrupar(alturas, configuracao, juntaCm);

            // Lajes e patamares que cruzam cada parede: a janela oferece o tratamento (cortar ou nascer sobre a laje).
            var processadasPorId = paredes.ProcessadasPorId;
            var interferenciasPorGrupo = grupos.ToDictionary(
                grupo => grupo.Id,
                grupo => (IReadOnlyList<Interferencia>)grupo.Paredes
                    .Where(processadasPorId.ContainsKey)
                    .SelectMany(id => DetectorDeInterferencias.Detectar(documento, processadasPorId[id], grupo.AlturaCm))
                    .ToList());

            // Cards: a variação (altura + lajes) que já foi feita no projeto vem com a pilha e o cortar/nascer gravados.
            var gravadas = RepositorioDasVariacoes.Carregar(documento).Variacoes;
            var cards = grupos.Select(grupo =>
            {
                var card = CardDeAltura.De(
                    grupo, configuracao, juntaCm,
                    id => processadasPorId[id].Eixo.Aberturas.Count > 0,
                    interferenciasPorGrupo.TryGetValue(grupo.Id, out var lista) ? lista : Array.Empty<Interferencia>(),
                    nome: id => NomesDasParedes.De(documento, id));
                return VariacaoDoCompletar.Aplicar(card, gravadas.GetValueOrDefault(VariacaoDoCompletar.Chave(card)));
            }).ToList();

            // Janela de cards: o usuário escolhe onde entra a fiada especial de cada altura.
            var escolhas = PerguntarNaJanela(documento, paredes, cards, configuracao, aplicacao.MainWindowHandle);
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
                    if (!escolhas.TryGetValue(grupo.Id, out var escolha))
                        continue;

                    // "Não considerar" por card: geral (zera tudo) ou por tipo (laje/patamar). Patamar em desenvolvimento → ignorado por padrão.
                    IReadOnlyList<Interferencia> interferenciasDoGrupo;
                    if (escolha.Ignorar || !interferenciasPorGrupo.TryGetValue(grupo.Id, out var lista))
                        interferenciasDoGrupo = Array.Empty<Interferencia>();
                    else
                        interferenciasDoGrupo = lista.Where(interferencia =>
                            !(interferencia.Tipo == TipoDeInterferencia.Laje && escolha.IgnorarLaje) &&
                            !(interferencia.Tipo == TipoDeInterferencia.Patamar && escolha.IgnorarPatamar)).ToList();

                    foreach (var paredeId in grupo.Paredes)
                    {
                        var interferenciasDaParede = interferenciasDoGrupo.Where(interferencia => PertenceAParede(interferencia, paredeId)).ToList();

                        // "Nascer sobre a laje" já entra aqui, deslocando as cotas; "cortar" é aplicado depois, só no trecho.
                        var fiadas = ComposicaoDeFiadas.Resolver(escolha.Fiadas, interferenciasDaParede, escolha.Modos, configuracao, juntaCm);

                        var resultado = CopiadorDeFiadas.Copiar(documento, paredeId,
                            MedidasDoCompletar.IdsDosBlocos(primeira, paredeId), MedidasDoCompletar.IdsDosBlocos(segunda, paredeId), fiadas, configuracao.AlturaDaFiadaCm);
                        criados += resultado.BlocosCriados;
                        avisos.AddRange(resultado.Avisos);

                        if (interferenciasDaParede.Count > 0 && processadasPorId.TryGetValue(paredeId, out var parede))
                        {
                            criados += AplicadorDeInterferencias.Cortar(documento, parede, interferenciasDaParede, escolha.Modos, fiadas, resultado.BlocosPorFiada, configuracao.AlturaDaFiadaCm, juntaCm, avisos);

                            // "Nascer sobre a laje" preenche o vazio deixado embaixo da fiada que nasceu (cheio fora do trecho, cortado no trecho).
                            var preenchimentos = ComposicaoDeFiadas.PlanejarPreenchimentos(escolha.Fiadas, interferenciasDaParede, escolha.Modos, configuracao, juntaCm);
                            criados += AplicadorDeInterferencias.Nascer(documento, parede, preenchimentos,
                                MedidasDoCompletar.IdsDosBlocos(primeira, paredeId), MedidasDoCompletar.IdsDosBlocos(segunda, paredeId), configuracao.AlturaDaFiadaCm, juntaCm, avisos);
                        }
                    }
                }

                RepositorioDoFluxo.Concluir(documento, paredes.Processadas.Select(parede => parede.Parede), EtapaDaParede.Completar);

                // O que foi escolhido em cada card fica gravado para a mesma variação (altura + lajes) da próxima vez.
                RepositorioDasVariacoes.Gravar(documento, cards
                    .Where(card => escolhas.ContainsKey(card.Id))
                    .GroupBy(VariacaoDoCompletar.Chave)
                    .ToDictionary(g => g.Key, g =>
                    {
                        var escolha = escolhas[g.First().Id];
                        var fiadas = escolha.Fiadas.Select(f => new FiadaDoCard(CardDeAltura.TipoParaTexto(f.Tipo), f.AlturaBlocoCm));
                        return VariacaoDoCompletar.Gravar(g.First(), fiadas, escolha.Modos);
                    }));
                transacao.Commit();
            }

            // Completadas à mão: o aviso do autocompletar delas sai da colmeia.
            AvisosDasParedes.Resolver(documento, paredes.Processadas.Select(parede => parede.Parede), TipoDeAviso.Completar);
            FiadasMudaram.DeCima(aplicacao, documento, paredes.Processadas.Select(parede => parede.Parede));
            completadas = paredes.Processadas.Select(parede => parede.Parede).ToList();

            var texto = $"Blocos criados: {criados}" + (acimaDaSegunda.Count > 0 ? $" (apagados antes: {acimaDaSegunda.Count})" : "");
            if (avisos.Count > 0)
                texto += "\n\n" + string.Join("\n", avisos);
            texto += "\n\nPara desfazer tudo: Ctrl+Z (uma vez).";
            if (mostrarResultado)
                TaskDialog.Show(Titulo, texto);
            return Result.Succeeded;
        }

        /// <summary>A interferência é desta parede (o Id vem como "paredeId:elementoId").</summary>
        private static bool PertenceAParede(Interferencia interferencia, string paredeId)
            => interferencia.Id.StartsWith(paredeId + ":", StringComparison.Ordinal);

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

        /// <summary>O que o usuário decidiu num card (lido do JSON da janela).</summary>
        private sealed record EscolhaDoCardLida(
            IReadOnlyList<FiadaComposta> Fiadas, bool Destravar, bool Ignorar, bool IgnorarLaje, bool IgnorarPatamar,
            IReadOnlyDictionary<string, ModoDeInterferencia> Modos);

        /// <summary>Abre a janela de cards (modal) e devolve a composição escolhida por card, ou null se cancelou.</summary>
        private static Dictionary<string, EscolhaDoCardLida>? PerguntarNaJanela(Document documento, ParedesDoComando paredes, IReadOnlyList<CardDeAltura> cards, ConfiguracaoPrimeiraFiada configuracao, IntPtr donoHandle)
        {
            Dictionary<string, EscolhaDoCardLida>? escolhas = null;
            var janela = new ReactWindow("index.html#/completar-fiadas", largura: 960, altura: 760, tamanhoFixo: false, donoHandle: donoHandle);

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
                            avisos = paredes.Avisos,
                            autocompletar = configuracao.CompletarFiadas.Autocompletar && !AutocompletarFiadas.EmDesenvolvimento,
                            autocompletarEmDesenvolvimento = AutocompletarFiadas.EmDesenvolvimento,
                            cards,
                        });
                        break;

                    case "confirmar":
                        escolhas = raiz.GetProperty("escolhas").EnumerateObject()
                            .ToDictionary(item => item.Name, item => LerEscolha(item.Value));
                        janela.Close();
                        break;

                    case "cancelar":
                        janela.Close();
                        break;

                    case "configBloco11":
                        // Toggle do rodapé: grava "usar o bloco de 11" no projeto (storage do documento), na hora.
                        var configuracaoAtual = RepositorioDeConfiguracao.Carregar(documento).Configuracao;
                        configuracaoAtual.CompletarFiadas.ConsiderarBlocoDe11 = raiz.GetProperty("considerar").GetBoolean();
                        RepositorioDeConfiguracao.SalvarNoProjeto(documento, configuracaoAtual);
                        break;

                    case "configAutocompletar":
                        // Toggle do rodapé: liga/desliga o autocompletar (docs/autocompletar.md) no projeto, na hora.
                        var configuracaoDoAuto = RepositorioDeConfiguracao.Carregar(documento).Configuracao;
                        configuracaoDoAuto.CompletarFiadas.Autocompletar = raiz.GetProperty("ligado").GetBoolean();
                        RepositorioDeConfiguracao.SalvarNoProjeto(documento, configuracaoDoAuto);
                        break;
                }
            };

            janela.ShowDialog();
            return escolhas;
        }

        private static EscolhaDoCardLida LerEscolha(JsonElement elemento)
        {
            var fiadas = elemento.GetProperty("fiadas").EnumerateArray()
                .Select(fiada => new FiadaComposta(
                    CardDeAltura.TipoDoTexto(fiada.GetProperty("tipo").GetString() ?? "normal"),
                    fiada.TryGetProperty("alturaBlocoCm", out var altura) && altura.ValueKind == JsonValueKind.Number ? altura.GetDouble() : 0))
                .ToList();

            var modos = new Dictionary<string, ModoDeInterferencia>();
            if (elemento.TryGetProperty("modos", out var m) && m.ValueKind == JsonValueKind.Object)
                foreach (var par in m.EnumerateObject())
                    modos[par.Name] = par.Value.GetString() == "nascer" ? ModoDeInterferencia.Nascer : ModoDeInterferencia.Cortar;

            var destravar = elemento.TryGetProperty("destravar", out var d) && d.ValueKind == JsonValueKind.True;
            var ignorar = elemento.TryGetProperty("ignorar", out var g) && g.ValueKind == JsonValueKind.True;
            var ignorarLaje = elemento.TryGetProperty("ignorarLaje", out var l) && l.ValueKind == JsonValueKind.True;
            // Patamar em desenvolvimento: ignorado por padrão quando a janela não mandar o flag.
            var ignorarPatamar = !elemento.TryGetProperty("ignorarPatamar", out var p) || p.ValueKind != JsonValueKind.False;
            return new EscolhaDoCardLida(fiadas, destravar, ignorar, ignorarLaje, ignorarPatamar, modos);
        }
    }
}
