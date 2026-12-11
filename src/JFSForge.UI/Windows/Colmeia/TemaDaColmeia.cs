using System.Windows.Media;

namespace JFSForge.UI.Windows.Colmeia
{
    /// <summary>Etapa do fluxo da parede que gerou a edição (G16) — define a cor da célula. Nós entram em Fiadas.</summary>
    /// <summary>Alerta: parede que pede ação (ex.: o autocompletar pulou). Não é edição — não conta no contador.</summary>
    public enum DominioDaEdicao { Fiadas, Completar, Compatibilizar, Armar, Manual, Alerta }

    /// <summary>Etapas já feitas na parede da célula (G16): viram os quatro pontos no pé do hexágono.</summary>
    [Flags]
    public enum EtapasFeitas { Nenhuma = 0, Fiadas = 1, Completar = 2, Compatibilizar = 4, Armar = 8, Todas = 15 }

    /// <summary>
    /// Cores do design system (tema.css) para WPF: escuro chapado, hairline, tints suaves do mesmo tom.
    /// Se tema.css mudar, mude aqui também.
    /// </summary>
    internal static class TemaDaColmeia
    {
        public static readonly Brush Fundo = Solido("#16171D");
        public static readonly Brush Superficie = Solido("#1D1E25");
        public static readonly Brush SuperficieElevada = Solido("#22232B");
        public static readonly Brush SuperficieHover = Solido("#262732");
        public static readonly Brush Borda = Solido("#2A2C35");
        public static readonly Brush BordaForte = Solido("#3A3D49");
        public static readonly Brush Texto = Solido("#ABB1BC");
        public static readonly Brush TextoForte = Solido("#F2F3F5");
        public static readonly Brush TextoFraco = Solido("#868D9B");
        public static readonly Brush Destaque = Solido("#13E8AF");
        public static readonly Brush DestaqueTexto = Solido("#4FE9C2");
        public static readonly Brush DestaqueSuave = Solido("#13E8AF", 0.14);
        public static readonly Brush Erro = Solido("#FB8A8A");
        public static readonly Brush ErroSuave = Solido("#FB8A8A", 0.12);

        /// <summary>Contorno do favo: neutro, visível sobre a vista clara ou escura do Revit.</summary>
        public static readonly Brush ContornoDoFavo = Solido("#868D9B", 0.9);

        public static readonly FontFamily Fonte = new("Segoe UI");

        /// <summary>
        /// Tom da etapa (paleta aprovada 09/12): contorno/texto no tom, preenchimento no tint suave (sobre o fundo opaco).
        /// Teal é exclusivo do OK e vermelho do Cancelar — nenhuma etapa usa esses tons.
        /// </summary>
        public static (Brush Tom, Brush Tint) DoDominio(DominioDaEdicao dominio) => dominio switch
        {
            DominioDaEdicao.Fiadas => (Fiadas, Solido("#60A5FA", 0.14)),
            DominioDaEdicao.Completar => (Completar, Solido("#FBBF24", 0.12)),
            DominioDaEdicao.Compatibilizar => (Compatibilizar, Solido("#F472B6", 0.13)),
            DominioDaEdicao.Armar => (Armar, Solido("#A78BFA", 0.14)),
            DominioDaEdicao.Alerta => (Alerta, Solido("#FF6B3D", 0.16)),
            _ => (TextoFraco, Solido("#868D9B", 0.12)),
        };

        public static readonly Brush Fiadas = Solido("#60A5FA");
        public static readonly Brush Completar = Solido("#FBBF24");
        public static readonly Brush Compatibilizar = Solido("#F472B6");
        public static readonly Brush Armar = Solido("#A78BFA");

        /// <summary>Coral de alerta: diferente das etapas, do teal (OK) e do vermelho rosado (Cancelar).</summary>
        public static readonly Brush Alerta = Solido("#FF6B3D");

        /// <summary>As quatro etapas na ordem do fluxo, com o tom de cada uma (pontos do hexágono).</summary>
        public static readonly (EtapasFeitas Etapa, string Nome, Brush Tom)[] Etapas =
        {
            (EtapasFeitas.Fiadas, "fiadas", Fiadas),
            (EtapasFeitas.Completar, "completar", Completar),
            (EtapasFeitas.Compatibilizar, "compatibilizar", Compatibilizar),
            (EtapasFeitas.Armar, "armar", Armar),
        };

        private static Brush Solido(string hex, double opacidade = 1)
        {
            var cor = (Color)ColorConverter.ConvertFromString(hex);
            cor.A = (byte)Math.Round(255 * opacidade);
            var pincel = new SolidColorBrush(cor);
            pincel.Freeze();
            return pincel;
        }
    }
}
