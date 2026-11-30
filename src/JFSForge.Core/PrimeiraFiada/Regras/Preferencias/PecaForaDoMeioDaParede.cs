using JFSForge.Core.PrimeiraFiada.Linhas;
using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Core.PrimeiraFiada.Regras.Preferencias
{
    /// <summary>
    /// Empurra peças para o meio da parede: peça fora do meio do trecho (entre inteiros) paga
    /// <see cref="Linhas.CustoDaPeca.ForaDoMeioDaParede"/> da tabela (linha 14: 4 e 9 = 50).
    /// Exceção: peça com <see cref="Linhas.CustoDaPeca.PodeFicarNaAmarracaoDoL"/> (linha 14: o 4) na amarração do L.
    /// Aberturas (D17): também não paga dentro de um vão que puxa compensadores nem no espaço de um vão colado no nó.
    /// </summary>
    public sealed class PecaForaDoMeioDaParede : IRegraDeModulacao
    {
        public string Id => "peca-fora-do-meio-da-parede";
        public string Nome => "Peça fora do meio da parede";
        public string Descricao => "Peça marcada na tabela (4 e 9) fora do meio do trecho custa pontos; o 4 pode ficar na amarração do L.";
        public TipoDeRegra Tipo => TipoDeRegra.Preferencia;
        public double PesoDeFabrica => 1;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            var tabela = candidato.Segmento.Linha.CustoDasPecas;
            var custo = 0.0;

            for (var indice = 0; indice < candidato.Pecas.Count; indice++)
            {
                var custoDaPeca = tabela.Da(candidato.Pecas[indice]);
                if (custoDaPeca.ForaDoMeioDaParede <= 0 || PosicaoNoTrecho.NoMeioDaParede(candidato, indice))
                    continue;

                if (custoDaPeca.PodeFicarNaAmarracaoDoL && PosicaoNoTrecho.NaAmarracaoDoL(candidato, indice))
                    continue;

                // Aberturas (D17): dentro do vão é para onde os compensadores devem ir; perto do nó valem compensadores.
                if (PosicaoNoTrecho.Lugar(candidato, indice) == LugarDaPeca.NoVao || PosicaoNoTrecho.NaZonaPertoDoNo(candidato, indice))
                    continue;

                custo += custoDaPeca.ForaDoMeioDaParede;
            }

            return ResultadoDeRegra.Custar(custo, custo > 0 ? "compensador fora do meio da parede" : null);
        }
    }
}
