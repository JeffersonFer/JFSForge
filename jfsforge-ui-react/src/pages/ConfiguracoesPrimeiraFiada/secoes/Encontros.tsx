import { Aviso, CabecalhoDeSecao, Grupo } from "../../../ui";
import { CampoEscolha } from "../camposLigados";

export function SecaoEncontros() {
  return (
    <>
      <CabecalhoDeSecao titulo="Encontros" descricao="Quem passa na 1ª fiada quando nenhuma das paredes do encontro tem blocos. A 2ª fiada é sempre o inverso." />
      <Aviso tom="informacao" titulo="T e cruz são decididos pelo encaixe">
        A parede que passa leva o 54 centrado; o plugin testa as combinações e fica com a que fecha melhor a modulação.
      </Aviso>
      <Grupo>
        <CampoEscolha
          caminho={["QuemPassa", "CantoL"]}
          rotulo="Canto em L"
          ajuda="Qual parede atravessa o canto na 1ª fiada."
          opcoes={[
            { valor: "Horizontal", rotulo: "Horizontal" },
            { valor: "Vertical", rotulo: "Vertical" },
            { valor: "MaisLonga", rotulo: "A mais longa" },
            { valor: "MaisCurta", rotulo: "A mais curta" },
          ]}
        />
        <CampoEscolha
          caminho={["QuemPassa", "Obliquo"]}
          rotulo="Encontro oblíquo"
          ajuda="Encontros fora de 90° não são amarrados; a regra só escolhe quem segue até a face."
          opcoes={[
            { valor: "MaisProximaDaHorizontal", rotulo: "Mais perto da horizontal" },
            { valor: "MaisLonga", rotulo: "A mais longa" },
          ]}
        />
        <CampoEscolha
          caminho={["QuemPassa", "Desempate"]}
          rotulo="Desempate"
          ajuda="Quando a regra não decide (paredes iguais ou a 45°)."
          opcoes={[
            { valor: "MaisAntiga", rotulo: "A mais antiga", detalhe: "A parede criada antes no Revit passa." },
            { valor: "MaisNova", rotulo: "A mais nova", detalhe: "A parede criada depois no Revit passa." },
          ]}
        />
      </Grupo>
    </>
  );
}
