import { Aviso, CabecalhoDeSecao, Grupo } from "../../../ui";
import { CampoNumerico, useLinhaDeBlocos } from "../camposLigados";
import { useJanela } from "../contexto";

export function SecaoLimites() {
  const { configuracao } = useJanela();
  const [linha, abasDasLinhas] = useLinhaDeBlocos(Object.keys(configuracao.Linhas));
  const base = ["Linhas", linha, "Limites"];

  return (
    <>
      <CabecalhoDeSecao titulo="Limites do gerador" descricao="Quantas combinações de peças o plugin testa em cada trecho." />
      <Aviso tom="atencao" titulo="Avançado">
        Limite baixo demais pode deixar de fora a única solução de um trecho; alto demais deixa o cálculo lento.
      </Aviso>
      {abasDasLinhas}
      <Grupo>
        <CampoNumerico caminho={[...base, "EspeciaisPorTrecho"]} rotulo="Peças especiais por trecho" ajuda="Sem contar as peças que fazem a quina." />
        <CampoNumerico caminho={[...base, "EspeciaisNoMeio"]} rotulo="Peças especiais no meio" ajuda="Centradas no trecho, com um inteiro entre elas." />
      </Grupo>
    </>
  );
}
