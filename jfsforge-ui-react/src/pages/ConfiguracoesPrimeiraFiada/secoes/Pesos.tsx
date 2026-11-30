import { CabecalhoDeSecao, Grupo } from "../../../ui";
import { CampoNumerico, useLinhaDeBlocos } from "../camposLigados";
import { useJanela } from "../contexto";
import { AvisoAvancado } from "./comum";

export function SecaoPesos() {
  const { configuracao } = useJanela();
  const [linha, abasDasLinhas] = useLinhaDeBlocos(Object.keys(configuracao.Linhas));
  const base = ["Linhas", linha, "Pesos"];

  return (
    <>
      <CabecalhoDeSecao titulo="Pesos" descricao="Custos que não dependem de uma peça: por peça usada, folga, juntas variáveis e amarração entre as fiadas." />
      <AvisoAvancado />
      {abasDasLinhas}
      <Grupo titulo="Modulação do trecho">
        <CampoNumerico caminho={[...base, "PorPecaUsada"]} rotulo="Por peça usada" ajuda="Desempata soluções de mesmo custo: menos peças, menos juntas." />
        <CampoNumerico caminho={[...base, "PorCentimetroDeFolga"]} rotulo="Por cm de folga" unidade="pts/cm" ajuda="Só na opção “folga na ponta livre”." />
      </Grupo>
      <Grupo titulo="Portas e janelas">
        <CampoNumerico caminho={[...base, "PecaRuimNoBatente"]} rotulo="Batente fora da regra" ajuda="Por batente com 4 ou 9 faceando, ou com sobra do recorte que não vira 19, 34 ou 39. Não elimina: o trecho nunca fica sem bloco." />
        <CampoNumerico caminho={[...base, "JuntaAlteradaLongeDoBatente"]} rotulo="Junta alterada longe do batente" ajuda="Em parede com vão, por junta à vista alterada fora da junta ao lado da peça do batente. Só desempata: o ajuste deve ficar junto do batente." />
      </Grupo>
      <Grupo titulo="Juntas variáveis (fora do módulo)">
        <CampoNumerico caminho={[...base, "PorCentimetroDeJuntaVariavel"]} rotulo="Por cm alterado" unidade="pts/cm" ajuda="Cada centímetro somado ou tirado das juntas." />
        <CampoNumerico caminho={[...base, "JuntaForaDaFaixaIdeal"]} rotulo="Junta fora da faixa ideal" ajuda="Por junta fora da faixa ideal — só se não houver outro jeito." />
      </Grupo>
      <Grupo titulo="Amarração entre a 1ª e a 2ª fiada">
        <CampoNumerico caminho={[...base, "JuntaAPrumo"]} rotulo="Junta a prumo" ajuda="Por junta de cima quase alinhada com uma de baixo." />
        <CampoNumerico caminho={[...base, "JuntaAPrumoAteCm"]} rotulo="A prumo até" ajuda="Distância entre juntas abaixo da qual é junta a prumo." />
        <CampoNumerico caminho={[...base, "AmarracaoFraca"]} rotulo="Amarração fraca" ajuda="Por junta pouco afastada da de baixo." />
        <CampoNumerico caminho={[...base, "AmarracaoFracaAteCm"]} rotulo="Fraca até" ajuda="Distância abaixo da qual a amarração é fraca." />
        <CampoNumerico caminho={[...base, "AmarracaoMenorQueMeioBloco"]} rotulo="Menor que meio bloco" ajuda="Por junta entre a amarração fraca e meio módulo." />
      </Grupo>
    </>
  );
}
