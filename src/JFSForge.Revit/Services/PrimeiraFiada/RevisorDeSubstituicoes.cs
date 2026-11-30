using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Core.PrimeiraFiada.Catalogo;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Existentes;
using JFSForge.Core.PrimeiraFiada.Geometria;
using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Revit.Domain;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>
    /// Fase 5 — revisão de substituições de peças após lançar/editar. Varre as paredes processadas (varredura volumétrica),
    /// acha os pares 34+19 → 54 e 39+19 → 54+4 e, se a opção estiver ligada e houver casos, pergunta se quer revisar; então
    /// dá zoom caso a caso e troca os blocos que o usuário aprovar. Desacoplado: chamado no fim dos comandos de lançamento/edição.
    /// </summary>
    internal static class RevisorDeSubstituicoes
    {
        private const double RaioDoZoomCm = 120;
        private const double MargemDeLeituraCm = 10;
        private const double ToleranciaDeEspessuraCm = 2;

        private enum Escolha { Substituir, Pular, SubstituirTodos, Cancelar }

        /// <param name="alturaDaFiadaCm">Altura de uma fiada (para ler também a 2ª fiada).</param>
        public static void Revisar(UIDocument documentoDaInterface, ParedesDoComando paredes, ConfiguracaoPrimeiraFiada configuracao, double alturaDaFiadaCm)
        {
            if (!configuracao.Substituicoes.Revisar || paredes.Processadas.Count == 0)
                return;

            var documento = documentoDaInterface.Document;

            var casos = new List<CasoDeSubstituicao>();
            foreach (var altura in new[] { 0.0, alturaDaFiadaCm })
            {
                var blocos = LeitorDeBlocosExistentes.Ler(documento, paredes.Processadas, MargemDeLeituraCm, altura);
                casos.AddRange(DetectorDeSubstituicoes.Detectar(blocos, paredes.EixosPorId, configuracao.Tolerancias));
            }

            // Só casos cujos dois blocos ainda existem (o usuário pode ter editado o trecho à mão).
            casos = casos.Where(caso => ExisteBloco(documento, caso.Maior) && ExisteBloco(documento, caso.Dezenove)).ToList();
            if (casos.Count == 0 || !PerguntarSeRevisa(casos.Count))
                return;

            var vista = documentoDaInterface.GetOpenUIViews().FirstOrDefault(aberta => aberta.ViewId == documento.ActiveView.Id);
            var zoomDeAntes = vista?.GetZoomCorners();
            var tiposDeBloco = LancadorDeBlocos.TiposDeBloco(documento);

            var substituidos = 0;
            var naoDeuParaTrocar = 0;
            var substituirTodos = false;

            using var grupo = new TransactionGroup(documento, "Substituições");
            grupo.Start();

            try
            {
                foreach (var caso in casos)
                {
                    if (!ExisteBloco(documento, caso.Maior) || !ExisteBloco(documento, caso.Dezenove))
                        continue;

                    Aproximar(documentoDaInterface, vista, caso);
                    Destacar(documentoDaInterface, caso);

                    var escolha = substituirTodos ? Escolha.Substituir : Perguntar(caso);
                    if (escolha == Escolha.Cancelar)
                        break;
                    if (escolha == Escolha.SubstituirTodos)
                        substituirTodos = true;
                    if (escolha == Escolha.Pular)
                        continue;

                    if (Substituir(documento, caso, configuracao.Catalogo, tiposDeBloco))
                        substituidos++;
                    else
                        naoDeuParaTrocar++;
                }
            }
            finally
            {
                documentoDaInterface.Selection.SetElementIds(new List<ElementId>());
                if (vista != null && zoomDeAntes is { Count: 2 })
                    vista.ZoomAndCenterRectangle(zoomDeAntes[0], zoomDeAntes[1]);
            }

            if (substituidos > 0)
                grupo.Assimilate();
            else
                grupo.RollBack();

            if (substituidos > 0 || naoDeuParaTrocar > 0)
            {
                var texto = $"{substituidos} substituição(ões) feita(s).";
                if (naoDeuParaTrocar > 0)
                    texto += $"\n{naoDeuParaTrocar} caso(s) sem tipo de bloco (54 ou 4) no catálogo/projeto: não trocados.";
                if (substituidos > 0)
                    texto += "\n\nPara desfazer as substituições: Ctrl+Z.";
                TaskDialog.Show("Substituições", texto);
            }
        }

        private static bool ExisteBloco(Document documento, BlocoExistente bloco)
            => long.TryParse(bloco.Identificador, out var valor)
               && documento.GetElement(new ElementId(valor)) is FamilyInstance instancia
               && RevitElementoIdentificador.IsBloco(instancia);

        private static void Aproximar(UIDocument documentoDaInterface, UIView? vista, CasoDeSubstituicao caso)
        {
            if (vista == null)
                return;

            var centro = (caso.Maior.Centro + caso.Dezenove.Centro) * 0.5;
            var raio = LeitorDeParedes.EmUnidadesInternas(RaioDoZoomCm);
            var x = LeitorDeParedes.EmUnidadesInternas(centro.X);
            var y = LeitorDeParedes.EmUnidadesInternas(centro.Y);
            vista.ZoomAndCenterRectangle(new XYZ(x - raio, y - raio, 0), new XYZ(x + raio, y + raio, 0));
            documentoDaInterface.RefreshActiveView();
        }

        private static void Destacar(UIDocument documentoDaInterface, CasoDeSubstituicao caso)
        {
            var ids = new List<ElementId>();
            if (long.TryParse(caso.Maior.Identificador, out var a)) ids.Add(new ElementId(a));
            if (long.TryParse(caso.Dezenove.Identificador, out var b)) ids.Add(new ElementId(b));
            documentoDaInterface.Selection.SetElementIds(ids);
        }

        private static bool PerguntarSeRevisa(int quantidade)
        {
            var janela = new TaskDialog("Substituições")
            {
                MainInstruction = $"{quantidade} caso(s) de substituição encontrado(s)",
                MainContent = "Pares de peças vizinhas que valem uma troca: 34+19 → 54 e 39+19 → 54+4. Quer revisar caso a caso, com zoom?",
                CommonButtons = TaskDialogCommonButtons.No,
            };
            janela.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Revisar os casos");
            return janela.Show() == TaskDialogResult.CommandLink1;
        }

        private static Escolha Perguntar(CasoDeSubstituicao caso)
        {
            var troca = caso.Tipo == TipoDeSubstituicao.TrintaQuatroMaisDezenove ? "34 + 19 → 54" : "39 + 19 → 54 + 4";
            var janela = new TaskDialog("Substituições")
            {
                MainInstruction = $"Substituir {troca}?",
                MainContent = "Os dois blocos destacados estão na vista. Escolha o que fazer neste caso.",
                CommonButtons = TaskDialogCommonButtons.Cancel,
            };
            janela.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Substituir");
            janela.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, "Pular este");
            janela.AddCommandLink(TaskDialogCommandLinkId.CommandLink3, "Substituir todos");

            return janela.Show() switch
            {
                TaskDialogResult.CommandLink1 => Escolha.Substituir,
                TaskDialogResult.CommandLink2 => Escolha.Pular,
                TaskDialogResult.CommandLink3 => Escolha.SubstituirTodos,
                _ => Escolha.Cancelar,
            };
        }

        /// <summary>Apaga os dois blocos e lança o novo arranjo (54, ou 54+4 com o 54 no lugar do 39). Falso se faltar o tipo.</summary>
        private static bool Substituir(Document documento, CasoDeSubstituicao caso, CatalogoDeTipos catalogo, Dictionary<string, FamilySymbol> tiposDeBloco)
        {
            var linha = RegistroDeLinhas.PorEspessura(caso.Maior.LarguraCm, ToleranciaDeEspessuraCm);
            if (linha == null)
                return false;

            // Ordem ao longo da linha e ponto inicial do vão combinado (extremo de trás do primeiro bloco).
            var direcao = caso.Maior.Direcao;
            var maiorPrimeiro = caso.Maior.Centro.Ponto(direcao) < caso.Dezenove.Centro.Ponto(direcao);
            var inicio = maiorPrimeiro ? caso.Maior : caso.Dezenove;
            var pontoInicial = inicio.Centro - direcao * (inicio.ComprimentoCm / 2);

            // Peças novas, na ordem (o 54 fica no lugar do 39; o 4 no lugar do 19).
            var novas = caso.Tipo == TipoDeSubstituicao.TrintaQuatroMaisDezenove
                ? new[] { 54 }
                : maiorPrimeiro ? new[] { 54, 4 } : new[] { 4, 54 };

            // Resolve os tipos antes de mexer no modelo (se faltar algum, não troca nada).
            var tipos = new List<(FamilySymbol tipo, int comprimento)>();
            foreach (var comprimento in novas)
            {
                var nome = catalogo.NomeDoTipo(linha.Id, comprimento);
                if (nome == null || !tiposDeBloco.TryGetValue(nome, out var tipo))
                    return false;
                tipos.Add((tipo, comprimento));
            }

            var maior = documento.GetElement(new ElementId(long.Parse(caso.Maior.Identificador))) as FamilyInstance;
            var dezenove = documento.GetElement(new ElementId(long.Parse(caso.Dezenove.Identificador))) as FamilyInstance;
            if (maior == null || dezenove == null)
                return false;

            var cota = maior.GetTransform().Origin.Z;
            var angulo = Math.Atan2(direcao.Y, direcao.X);

            using var transacao = new Transaction(documento, "Substituir peças");
            transacao.Start();

            documento.Delete(maior.Id);
            documento.Delete(dezenove.Id);

            var avanco = 0.0;
            foreach (var (tipo, comprimento) in tipos)
            {
                var centro = pontoInicial + direcao * (avanco + comprimento / 2.0);
                var ponto = new XYZ(LeitorDeParedes.EmUnidadesInternas(centro.X), LeitorDeParedes.EmUnidadesInternas(centro.Y), cota);
                LancadorDeBlocos.Colocar(documento, tipo, ponto, angulo);
                avanco += comprimento + linha.JuntaCm;
            }

            transacao.Commit();
            return true;
        }
    }
}
