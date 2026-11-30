using Autodesk.Revit.DB;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>
    /// Cores do comando Edição na vista ativa (D20): azul claro = escolhida, esperando; verde = já processada. Guarda a
    /// sobreposição que cada parede tinha antes, para devolver no fim; as que ficaram fora do módulo voltam vermelhas.
    /// Os métodos que pintam devem ser chamados dentro de uma transação aberta.
    /// </summary>
    internal sealed class CoresDaEdicao
    {
        private static readonly Color AzulClaro = new(135, 206, 250);
        private static readonly Color Verde = new(0, 176, 80);

        private readonly View vista;
        private readonly Dictionary<ElementId, OverrideGraphicSettings> sobreposicoesOriginais = new();
        private readonly OverrideGraphicSettings? azul;
        private readonly OverrideGraphicSettings? verde;
        private readonly OverrideGraphicSettings? vermelho;

        public CoresDaEdicao(Document documento, View vista)
        {
            this.vista = vista;
            VistaAceitaCores = vista.AreGraphicsOverridesAllowed();
            if (!VistaAceitaCores)
                return;

            azul = MarcadorDeParedesForaDoModulo.SobreposicaoSolida(documento, AzulClaro);
            verde = MarcadorDeParedesForaDoModulo.SobreposicaoSolida(documento, Verde);
            vermelho = MarcadorDeParedesForaDoModulo.SobreposicaoSolida(documento, MarcadorDeParedesForaDoModulo.Vermelho);
        }

        /// <summary>False se a vista não aceita sobreposição de gráficos (a Edição funciona, só não pinta).</summary>
        public bool VistaAceitaCores { get; }

        public string NomeDaVista => vista.Name;

        /// <summary>Escolhida, esperando a vez.</summary>
        public void MarcarComoPendente(Wall parede) => Pintar(parede, azul);

        /// <summary>Já processada.</summary>
        public void MarcarComoProcessada(Wall parede) => Pintar(parede, verde);

        /// <summary>
        /// Devolve a cor de antes a todas as paredes pintadas. As fora do módulo ficam vermelhas; as que fecharam no módulo
        /// perdem o nosso vermelho se <paramref name="podeTirarOVermelho"/> disser que sim (a 2ª sozinha não tira: a parede
        /// pode estar vermelha por causa da 1ª).
        /// </summary>
        public void Restaurar(IReadOnlySet<ElementId> foraDoModulo, Func<ElementId, bool> podeTirarOVermelho)
        {
            if (!VistaAceitaCores)
                return;

            foreach (var (id, original) in sobreposicoesOriginais)
            {
                if (foraDoModulo.Contains(id))
                    vista.SetElementOverrides(id, vermelho);
                else if (MarcadorDeParedesForaDoModulo.EhNossaMarca(original) && podeTirarOVermelho(id))
                    vista.SetElementOverrides(id, new OverrideGraphicSettings());
                else
                    vista.SetElementOverrides(id, original);
            }
        }

        private void Pintar(Wall parede, OverrideGraphicSettings? sobreposicao)
        {
            if (sobreposicao == null)
                return;

            if (!sobreposicoesOriginais.ContainsKey(parede.Id))
                sobreposicoesOriginais[parede.Id] = vista.GetElementOverrides(parede.Id);
            vista.SetElementOverrides(parede.Id, sobreposicao);
        }
    }
}
