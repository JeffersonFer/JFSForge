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
        <CampoNumerico caminho={[...base, "DefasagemDaSegundaFiadaCm"]} rotulo="Defasagem da 2ª fiada" ajuda="A 2ª fiada é a 1ª deslocada esta medida ao longo da parede (meio bloco: 20 cm no módulo 40). O plugin testa os dois lados." />
        <CampoNumerico caminho={[...base, "DeslocamentoMaximoDaPecaDeTCm"]} rotulo="Deslocamento máximo da peça de T" ajuda="Caso raro: se o trecho ao lado do T ficaria vazio (nenhuma peça cabe), o 54 sai do centro do T o mínimo para caber uma peça, até esta medida. 20 cm: o 54 ainda cobre a parede do T inteira. 0 = sempre centrado." />
      </Grupo>
    </>
  );
}
