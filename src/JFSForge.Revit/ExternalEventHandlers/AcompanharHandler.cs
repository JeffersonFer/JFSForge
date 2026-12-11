using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Core.PrimeiraFiada.Acompanhamento;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Revit.Services.PrimeiraFiada;
using JFSForge.Revit.Services.Desenvolvedor;
using Autodesk.Revit.UI.Selection;
using System.Diagnostics;
using System.IO;
using JFSForge.Revit.Application;
using JFSForge.UI.Windows;

namespace JFSForge.Revit.ExternalEventHandlers
{
    /// <summary>
    /// Ações da janela "Acompanhar" que precisam da API do Revit (thread principal): carregar o estado,
    /// atualizar o quantitativo (contar + gravar), ligar/desligar um bloco em uso e as opções de portas e janelas na
    /// modulação (as duas gravadas na configuração do projeto) e as ferramentas de desenvolvedor (Ler parede).
    /// </summary>
    internal class AcompanharHandler : IHandlerDeJanela
    {
        public string Acao { get; set; } = "carregar";
        public string? Linha { get; set; }
        public int Comprimento { get; set; }
        public string? Campo { get; set; }
        public bool Ligado { get; set; }
        public double Valor { get; set; }
        public string? Arquivo { get; set; }
        public ReactWindow? Janela { get; set; }

        public void Execute(UIApplication app)
        {
            try
            {
                var documento = app.ActiveUIDocument?.Document;
                if (documento == null)
                {
                    EnviarErro("Abra um projeto para acompanhar os blocos.");
                    return;
                }

                if (Acao == "atualizar")
                {
                    var historico = RepositorioDeAcompanhamento.Carregar(documento);
                    var contagem = ContadorDeBlocosDoModelo.Contar(documento);
                    contagem.Alvenaria = new AlvenariaDoRegistro { Real = MedidorDeAlvenariaReal.Medir(documento) };
                    historico.Acrescentar(contagem);
                    RepositorioDeAcompanhamento.Salvar(documento, historico);
                }
                else if (Acao == "limpar")
                {
                    RepositorioDeAcompanhamento.Salvar(documento, new HistoricoDeAcompanhamento());
                }
                else if (Acao == "configDeslocamentoDoT")
                {
                    ConfigurarDeslocamentoDoT(documento);
                }
                else if (Acao == "configAberturas")
                {
                    ConfigurarAberturas(documento);
                }
                else if (Acao == "lerParede")
                {
                    LerParede(app);
                    return;
                }
                else if (Acao == "lerParedes")
                {
                    LerParedes(app);
                    return;
                }
                else if (Acao == "abrirLeitura")
                {
                    AbrirLeitura();
                    return;
                }
                else if (Acao == "alternarUso")
                {
                    AlternarUso(documento);
                }

                EnviarEstado(documento);
            }
            catch (Exception e)
            {
                EnviarErro(e.Message);
            }
        }


        /// <summary>
        /// Desenvolvedor › Ler várias paredes: as paredes selecionadas (2 ou mais) ou as que o usuário escolher (Concluir
        /// na barra de opções); grava todas num JSON só (<see cref="LeituraDaParede.GravarVarias"/>). Esc cancela.
        /// </summary>
        private void LerParedes(UIApplication app)
        {
            var uidoc = app.ActiveUIDocument;
            var documento = uidoc.Document;
            var paredes = uidoc.Selection.GetElementIds().Select(documento.GetElement).OfType<Wall>().ToList();
            if (paredes.Count < 2)
            {
                try
                {
                    paredes = uidoc.Selection.PickObjects(ObjectType.Element, new SoParedes(), "Selecione as paredes para ler e clique em Concluir (Esc cancela)")
                        .Select(referencia => documento.GetElement(referencia)).OfType<Wall>().ToList();
                }
                catch (Autodesk.Revit.Exceptions.OperationCanceledException)
                {
                    Janela?.EnviarMensagemParaReact(new { tipo = "leituraCancelada" });
                    return;
                }
            }
            if (paredes.Count == 0)
            {
                Janela?.EnviarMensagemParaReact(new { tipo = "leituraCancelada" });
                return;
            }

            var (arquivo, resumo) = LeituraDaParede.GravarVarias(documento, paredes);
            Janela?.EnviarMensagemParaReact(new { tipo = "leitura", arquivo, resumo });
        }

        /// <summary>
        /// Desenvolvedor › Ler parede: a parede selecionada (se for uma só) ou a que o usuário clicar; grava tudo o que está
        /// em volta dela num JSON (<see cref="LeituraDaParede"/>). Esc cancela.
        /// </summary>
        private void LerParede(UIApplication app)
        {
            var uidoc = app.ActiveUIDocument;
            var documento = uidoc.Document;
            var selecionadas = uidoc.Selection.GetElementIds().Select(documento.GetElement).OfType<Wall>().ToList();
            Wall parede;
            if (selecionadas.Count == 1)
                parede = selecionadas[0];
            else
            {
                try
                {
                    var referencia = uidoc.Selection.PickObject(ObjectType.Element, new SoParedes(), "Clique na parede para ler (Esc cancela)");
                    parede = (Wall)documento.GetElement(referencia);
                }
                catch (Autodesk.Revit.Exceptions.OperationCanceledException)
                {
                    Janela?.EnviarMensagemParaReact(new { tipo = "leituraCancelada" });
                    return;
                }
            }

            var (arquivo, resumo) = LeituraDaParede.Gravar(documento, parede);
            Janela?.EnviarMensagemParaReact(new { tipo = "leitura", arquivo, resumo });
        }

        /// <summary>Abre o Explorer com o arquivo da última leitura selecionado.</summary>
        private void AbrirLeitura()
        {
            if (Arquivo != null && File.Exists(Arquivo))
                Process.Start("explorer.exe", $"/select,\"{Arquivo}\"");
        }

        private sealed class SoParedes : ISelectionFilter
        {
            public bool AllowElement(Element elemento) => elemento is Wall;
            public bool AllowReference(Reference referencia, XYZ posicao) => false;
        }
        /// <summary>Liga/desliga um bloco em uso (entre nós ou pontas soltas) e grava a configuração no projeto.</summary>
        private void AlternarUso(Document documento)
        {
            if (string.IsNullOrEmpty(Linha) || string.IsNullOrEmpty(Campo))
                return;

            var linhaDeFabrica = RegistroDeLinhas.PorId(Linha!);
            // O inteiro nunca é desligado: sem ele não há modulação.
            if (linhaDeFabrica?.PorComprimento(Comprimento)?.Cumpre(PapelPeca.Inteiro) == true)
                return;

            var configuracao = RepositorioDeConfiguracao.Carregar(documento).Configuracao;
            if (!configuracao.Linhas.TryGetValue(Linha!, out var ajustes) || !ajustes.Pecas.TryGetValue(Comprimento, out var custo))
                return;

            ajustes.Pecas[Comprimento] = Campo == "pontasSoltas"
                ? custo with { UsarNasPontasSoltas = Ligado }
                : custo with { UsarEntreOsNos = Ligado };

            RepositorioDeConfiguracao.SalvarNoProjeto(documento, configuracao);
        }


        /// <summary>Limite da peça de T da linha (o mesmo campo de Limites nas configurações das fiadas). Grava no projeto.</summary>
        private void ConfigurarDeslocamentoDoT(Document documento)
        {
            if (Linha == null)
                return;

            var configuracao = RepositorioDeConfiguracao.Carregar(documento).Configuracao;
            if (!configuracao.Linhas.TryGetValue(Linha, out var ajustes))
                return;

            ajustes.Limites = ajustes.Limites with
            {
                DeslocamentoMaximoDaPecaDeTCm = AjustesDaLinha.FaixaDeslocamentoDaPecaDeT.Ajustar(Valor),
            };
            RepositorioDeConfiguracao.SalvarNoProjeto(documento, configuracao);
        }
        /// <summary>
        /// Portas e janelas na modulação (as mesmas opções das configurações das fiadas), para mudar durante a edição.
        /// Grava a configuração no projeto.
        /// </summary>
        private void ConfigurarAberturas(Document documento)
        {
            var configuracao = RepositorioDeConfiguracao.Carregar(documento).Configuracao;
            switch (Campo)
            {
                case "considerarNaModulacao":
                    configuracao.Aberturas.ConsiderarNaModulacao = Ligado;
                    break;
                case "compensadoresSobJanelas":
                    configuracao.Aberturas.CompensadoresSobJanelas = Ligado;
                    break;
                default:
                    return;
            }
            RepositorioDeConfiguracao.SalvarNoProjeto(documento, configuracao);
        }

        /// <summary>Monta e envia o estado completo (linhas + interruptores + histórico) para a interface.</summary>
        private void EnviarEstado(Document documento)
        {
            var configuracao = RepositorioDeConfiguracao.Carregar(documento).Configuracao;
            var historico = RepositorioDeAcompanhamento.Carregar(documento);

            var linhas = RegistroDeLinhas.Todas.Select(linha =>
            {
                configuracao.Linhas.TryGetValue(linha.Id, out var ajustes);
                var pecas = linha.Pecas.Select(peca =>
                {
                    var temCusto = ajustes != null && ajustes.Pecas.TryGetValue(peca.ComprimentoCm, out var custo);
                    return new
                    {
                        comprimento = peca.ComprimentoCm,
                        modulo = peca.Cumpre(PapelPeca.Inteiro),
                        entreNos = !temCusto || ajustes!.Pecas[peca.ComprimentoCm].UsarEntreOsNos,
                        pontasSoltas = !temCusto || ajustes!.Pecas[peca.ComprimentoCm].UsarNasPontasSoltas,
                    };
                }).ToList();

                // Limite da peça de T (só na linha que tem peça de T).
                double? deslocamentoMaximoDoTCm = linha.Principal(PapelPeca.T) == null ? null
                    : (ajustes?.Limites ?? linha.Limites).DeslocamentoMaximoDaPecaDeTCm;

                return new { id = linha.Id, rotulo = Rotulo(linha.Id), pecas, deslocamentoMaximoDoTCm };
            }).ToList();

            var registros = historico.Registros.Select(registro => new
            {
                momento = registro.Momento.ToString("dd/MM/yyyy HH:mm"),
                data = registro.Momento.ToString("dd/MM/yyyy HH:mm"),
                contagens = registro.PorLinha,
                alvenaria = registro.Alvenaria == null ? null : new
                {
                    real = ParaAInterface(registro.Alvenaria.Real),
                    semBlocos = ParaAInterface(registro.Alvenaria.SemBlocos),
                    pilaretes = ParaAInterface(registro.Alvenaria.Pilaretes),
                },
            }).ToList();

            var aberturas = new
            {
                considerarNaModulacao = configuracao.Aberturas.ConsiderarNaModulacao,
                compensadoresSobJanelas = configuracao.Aberturas.CompensadoresSobJanelas,
            };
            Janela?.EnviarMensagemParaReact(new { tipo = "estado", linhas, historico = registros, aberturas });
        }

        /// <summary>Quantitativo de alvenaria no formato da interface (nulo se a forma de cálculo não foi feita).</summary>
        private static object? ParaAInterface(QuantitativoDeAlvenaria? q) => q == null ? null : new
        {
            areaM2 = q.AreaM2,
            areaDosBlocosM2 = q.AreaDosBlocosM2,
            areaDasAberturasM2 = q.AreaDasAberturasM2,
            blocosSemArea = q.BlocosSemArea,
            aberturasSemMedida = q.AberturasSemMedida,
            acoKg = q.AcoKg,
            acoVerticalKg = q.AcoVerticalKg,
            acoHorizontalKg = q.AcoHorizontalKg,
            barrasSemMassa = q.BarrasSemMassa,
            grauteM3 = q.GrauteM3,
            grauteDosPilaretesM3 = q.GrauteDosPilaretesM3,
            grauteHorizontalM3 = q.GrauteHorizontalM3,
            grautesSemVolume = q.GrautesSemVolume,
        };

        /// <summary>"14x39" → "14 × 39".</summary>
        private static string Rotulo(string linhaId)
        {
            var partes = linhaId.Split('x');
            return partes.Length == 2 ? $"{partes[0]} × {partes[1]}" : linhaId;
        }

        private void EnviarErro(string mensagem) => Janela?.EnviarMensagemParaReact(new { tipo = "erro", mensagem });

        public string GetName() => "Acompanhar blocos";
    }
}
