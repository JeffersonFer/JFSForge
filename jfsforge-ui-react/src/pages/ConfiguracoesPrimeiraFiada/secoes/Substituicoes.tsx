import { CabecalhoDeSecao, Grupo } from "../../../ui";
import { CampoLigado, InterruptorLigado } from "../camposLigados";

/**
 * Revisão de substituições de peças (Fase 5): ao fim do lançamento/edição, o plugin procura pares vizinhos 34+19 e 39+19
 * e, se houver, pergunta se você quer revisar — dando zoom caso a caso. 34+19 vira um 54; 39+19 vira 54+4 (54 no lugar do 39).
 */
export function SecaoSubstituicoes() {
  return (
    <>
      <CabecalhoDeSecao
        titulo="Substituições"
        descricao="Depois de lançar ou editar, o plugin pode revisar pares de peças vizinhas que valem uma troca: 34+19 vira um 54; 39+19 vira 54+4 (o 54 fica no lugar do 39). A troca é caso a caso, com zoom, e você decide em cada um."
      />
      <Grupo>
        <CampoLigado
          caminho={["Substituicoes", "Revisar"]}
          rotulo="Revisar substituições após lançar/editar"
          ajuda="Ligada: se houver casos, aparece um aviso perguntando se quer revisar; então o plugin dá zoom em cada caso e você aprova a troca. Sem casos, nada aparece."
        >
          <InterruptorLigado caminho={["Substituicoes", "Revisar"]} rotuloAcessivel="Revisar substituições após lançar ou editar" />
        </CampoLigado>
      </Grupo>
    </>
  );
}
