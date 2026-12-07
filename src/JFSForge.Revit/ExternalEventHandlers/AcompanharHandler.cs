using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Core.PrimeiraFiada.Acompanhamento;
using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Revit.Services.PrimeiraFiada;
using JFSForge.Revit.Application;
using JFSForge.UI.Windows;

namespace JFSForge.Revit.ExternalEventHandlers
{
    /// <summary>
    /// Ações da janela "Acompanhar" que precisam da API do Revit (thread principal): carregar o estado,
    /// atualizar o quantitativo (contar + gravar) e ligar/desligar um bloco em uso na configuração do projeto.
    /// </summary>
    internal class AcompanharHandler : IHandlerDeJanela
    {
        public string Acao { get; set; } = "carregar";
        public string? Linha { get; set; }
        public int Comprimento { get; set; }
        public string? Campo { get; set; }
        public bool Ligado { get; set; }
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

                return new { id = linha.Id, rotulo = Rotulo(linha.Id), pecas };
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

            Janela?.EnviarMensagemParaReact(new { tipo = "estado", linhas, historico = registros });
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
