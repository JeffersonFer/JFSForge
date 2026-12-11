using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using JFSForge.Revit.Services.PrimeiraFiada;
using JFSForge.UI.Windows.Colmeia;

namespace JFSForge.Revit.Services.Agrupador
{
    /// <summary>
    /// Colmeia só de avisos (docs/autocompletar.md): abre quando o autocompletar pula paredes e o editor de grupos não
    /// está aberto — inclusive com o agrupador desligado, para dar acesso rápido às elevações. Sem OK nem Cancelar (não há
    /// rodada); o selo do núcleo diz que o agrupador está desligado (ou que o editor está fechado). Some sozinha quando
    /// todos os avisos forem resolvidos; o editor de grupos, ao abrir, assume os avisos e fecha esta.
    /// </summary>
    internal sealed class QuadroDeAvisos
    {
        public static QuadroDeAvisos? Aberto { get; private set; }

        private readonly UIApplication _aplicacao;
        private readonly Document _documento;
        private readonly JanelaDaColmeia _janela;
        private readonly ExternalEvent _evento;
        private readonly AcoesDoQuadro _acoes = new();
        private readonly Dictionary<string, ElementId> _elevacaoDaCelula = new();

        private QuadroDeAvisos(UIApplication aplicacao, Document documento)
        {
            _aplicacao = aplicacao;
            _documento = documento;
            _acoes.Quadro = this;
            _evento = ExternalEvent.Create(_acoes);
            _janela = new JanelaDaColmeia(aplicacao.MainWindowHandle) { PermiteDesfazer = false };
            _janela.ModoSoAvisos(RepositorioDoAgrupador.EstaLigado(documento) ? "editor fechado" : "agrupador desligado");
            _janela.Saiu += () => Pedir(null);
            _janela.AbrirPedido += celula =>
            {
                if (_elevacaoDaCelula.TryGetValue(celula.Id, out var vista))
                    Pedir(vista);
            };
        }

        /// <summary>Abre (ou atualiza) a colmeia de avisos do projeto. Precisa do contexto da API.</summary>
        public static void Abrir(UIApplication aplicacao, Document documento)
        {
            if (Aberto != null && !Aberto._documento.Equals(documento))
                Aberto.Fechar();
            if (Aberto == null)
            {
                var quadro = new QuadroDeAvisos(aplicacao, documento);
                aplicacao.Application.DocumentClosing += quadro.AoFechar;
                AvisosDasParedes.Mudou += quadro.AoMudarAvisos;
                quadro._janela.Show();
                Aberto = quadro;
            }
            Aberto.Sincronizar();
        }

        /// <summary>Fecha a colmeia (os avisos continuam guardados). Precisa do contexto da API.</summary>
        public void Fechar()
        {
            if (Aberto == this)
                Aberto = null;
            void Passo(Action acao) { try { acao(); } catch (Exception) { /* segue fechando */ } }
            Passo(() => _aplicacao.Application.DocumentClosing -= AoFechar);
            Passo(() => AvisosDasParedes.Mudou -= AoMudarAvisos);
            Passo(() => _janela.Close());
            Passo(() => _evento.Dispose());
        }

        private void AoMudarAvisos(Document documento)
        {
            if (documento.Equals(_documento))
                Sincronizar();
        }

        /// <summary>As células seguem a lista: entra o aviso novo, sai o resolvido; lista vazia fecha a colmeia.</summary>
        private void Sincronizar()
        {
            if (CelulasDeAviso.Sincronizar(_janela, _elevacaoDaCelula, _documento) == 0)
                Pedir(null); // fecha no contexto da API
        }

        private void AoFechar(object? sender, DocumentClosingEventArgs e)
        {
            if (!e.Document.Equals(_documento))
                return;
            AvisosDasParedes.Esquecer(_documento);
            Fechar();
        }

        /// <summary>Vista = abrir a elevação; null = fechar.</summary>
        private void Pedir(ElementId? vista)
        {
            _acoes.Pendentes.Enqueue(vista);
            _evento.Raise();
        }

        private sealed class AcoesDoQuadro : IExternalEventHandler
        {
            public QuadroDeAvisos? Quadro { get; set; }
            public Queue<ElementId?> Pendentes { get; } = new();

            public void Execute(UIApplication app)
            {
                while (Pendentes.Count > 0)
                {
                    var vista = Pendentes.Dequeue();
                    try
                    {
                        if (Quadro == null)
                            return;
                        if (vista == null)
                            Quadro.Fechar();
                        else if (vista != ElementId.InvalidElementId && app.ActiveUIDocument?.Document.Equals(Quadro._documento) == true
                                 && Quadro._documento.GetElement(vista) is View elevacao)
                            app.ActiveUIDocument.RequestViewChange(elevacao);
                    }
                    catch (Exception erro)
                    {
                        TaskDialog.Show("Avisos das paredes", $"Não foi possível concluir: {erro.Message}");
                    }
                }
            }

            public string GetName() => "JFS Forge · Avisos das paredes";
        }
    }
}
