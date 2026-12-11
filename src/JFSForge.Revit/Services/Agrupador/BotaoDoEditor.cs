using System.IO;
using System.Reflection;
using System.Windows.Media.Imaging;
using Autodesk.Revit.UI;

namespace JFSForge.Revit.Services.Agrupador
{
    /// <summary>
    /// Botão "Edição" do ribbon como interruptor visual do editor de grupos: desligado = hexágonos vazados ("Edição");
    /// ligado = hexágonos preenchidos com o centro azul ("Editando"). A sessão chama <see cref="Mostrar"/> ao abrir e fechar.
    /// </summary>
    internal static class BotaoDoEditor
    {
        private const string TextoDesligado = "Edição";
        private const string TextoLigado = "Editando";

        private const string DicaDesligado =
            "Editor de grupos: edite qualquer parede de qualquer grupo com qualquer ferramenta; a colmeia registra " +
            "(duplo clique abre a elevação). OK replica a última editada de cada grupo, Cancelar desfaz, Sair fecha. " +
            "Fica bloqueado até o Agrupador avançado ser ligado no projeto (o Ligar confere os pré-requisitos)";

        private const string DicaLigado = "Editor de grupos aberto: use a colmeia (OK, Cancelar, Sair).";

        private static PushButton? _botao;

        public static void Registrar(PushButton? botao)
        {
            _botao = botao;
            Mostrar(ligado: false);
        }

        public static void Mostrar(bool ligado)
        {
            if (_botao == null)
                return;
            try
            {
                var nome = ligado ? "EditorDeGruposLigado" : "EditorDeGrupos";
                _botao.LargeImage = Imagem($"{nome}32.png");
                _botao.Image = Imagem($"{nome}16.png");
                _botao.ItemText = ligado ? TextoLigado : TextoDesligado;
                _botao.ToolTip = ligado ? DicaLigado : DicaDesligado;
            }
            catch (Exception)
            {
                // Ícone é só indicação: falha aqui não pode atrapalhar o editor.
            }
        }

        private static BitmapImage? Imagem(string arquivo)
        {
            var pasta = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            var caminho = Path.Combine(pasta!, "Resources", arquivo);
            return File.Exists(caminho) ? new BitmapImage(new Uri(caminho, UriKind.Absolute)) : null;
        }
    }
}
