using JFSForge.Core.PrimeiraFiada.Aberturas;
using JFSForge.Core.PrimeiraFiada.Modulacao;

namespace JFSForge.Core.PrimeiraFiada.Regras.Preferencias
{
    /// <summary>
    /// Em trecho com porta ou janela, o ajuste de junta fica na junta ao lado da peça do batente (D17): cada junta à vista
    /// alterada longe dos batentes paga <see cref="Linhas.PesosDaLinha.JuntaAlteradaLongeDoBatente"/>. Quando o ajuste
    /// passa de 2 cm ele precisa ser distribuído, e todas as soluções pagam; a regra só desempata em favor de concentrar.
    /// </summary>
    public sealed class AjusteNaJuntaDoBatente : IRegraDeModulacao
    {
        public string Id => "ajuste-na-junta-do-batente";
        public string Nome => "Ajuste na junta do batente";
        public string Descricao => "Em trecho com vão, a junta alterada deve ser a do lado da peça do batente, não as do resto da parede.";
        public TipoDeRegra Tipo => TipoDeRegra.Preferencia;
        public double PesoDeFabrica => 1;

        public ResultadoDeRegra Avaliar(Candidato candidato, ContextoDeAvaliacao contexto)
        {
            if (!candidato.Segmento.TemVaos || !candidato.TemJuntasVariaveis)
                return ResultadoDeRegra.Ok;

            var juntasDosBatentes = JuntasAoLadoDasPecasDosBatentes(candidato);
            var longe = candidato.JuntasVariaveis().Count(junta => !juntasDosBatentes.Any(posicao => Math.Abs(posicao - junta.InicioCm) < 1e-6));

            return ResultadoDeRegra.Custar(longe * candidato.Segmento.Linha.Pesos.JuntaAlteradaLongeDoBatente,
                                           longe > 0 ? $"{longe} junta(s) alterada(s) longe dos batentes" : null);
        }

        /// <summary>Início da junta do lado de fora de cada peça de batente (a que pode receber o ajuste).</summary>
        private static List<double> JuntasAoLadoDasPecasDosBatentes(Candidato candidato)
        {
            var posicionadas = candidato.Posicionadas();
            var juntas = new List<double>();

            foreach (var batente in PosicaoNoTrecho.Batentes(candidato))
            {
                if (batente.IndiceDaPeca is not { } indice || batente.Encontro is not (EncontroComOBatente.Faceando or EncontroComOBatente.Atravessando))
                    continue;

                if (batente.LadoDoInicioDoVao && indice > 0)
                    juntas.Add(posicionadas[indice - 1].FimCm);
                else if (!batente.LadoDoInicioDoVao)
                    juntas.Add(posicionadas[indice].FimCm);
            }

            return juntas;
        }
    }
}
