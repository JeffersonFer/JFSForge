import { CabecalhoDeSecao, Grupo } from "../../../ui";
import { CampoEscolha, CampoNumerico } from "../camposLigados";

export function SecaoFiada() {
  return (
    <>
      <CabecalhoDeSecao titulo="Fiada" descricao="Medidas verticais, como a 2ª fiada é tirada da 1ª e os comandos de edição." />
      <Grupo>
        <CampoNumerico caminho={["AlturaDaFiadaCm"]} rotulo="Altura da fiada" ajuda="Bloco + junta horizontal. A 2ª fiada é lançada esta altura acima da base da parede." />
      </Grupo>
      <Grupo titulo="2ª fiada">
        <CampoEscolha
          caminho={["SegundaFiada", "Direcao"]}
          rotulo="Lado da defasagem"
          ajuda="A 2ª fiada é a 1ª deslocada meio bloco (a defasagem fica em Avançado › Limites, por linha). O plugin testa os dois lados e fica com o melhor."
          opcoes={[
            { valor: "PorTrecho", rotulo: "Por trecho", recomendada: true, detalhe: "Cada trecho entre nós escolhe o seu lado: economiza peças especiais." },
            { valor: "ParedeInteira", rotulo: "Parede inteira", detalhe: "Um lado só para a parede toda, como se faz à mão." },
          ]}
        />
      </Grupo>
      <Grupo titulo="Completar fiadas">
        <CampoNumerico caminho={["CompletarFiadas", "AlturaDoBlocoEspecialCm"]} rotulo="Bloco especial (BLOCO11)" ajuda="Sobra no topo que dá exatamente este bloco (+ junta): os blocos da fiada recebem BLOCO11 = sim." />
        <CampoNumerico caminho={["CompletarFiadas", "MenorBlocoEspecialCm"]} rotulo="Menor bloco de ajuste" ajuda="Sobra que daria um bloco menor que isto fica sem bloco, e o card mostra o erro." />
      </Grupo>
      <Grupo titulo="Edição">
        <CampoEscolha
          caminho={["Edicao", "Fluxo"]}
          rotulo="Como escolher as paredes"
          ajuda="O comando Edição refaz a 1ª e/ou a 2ª fiada parede por parede, na ordem dos cliques: cada parede pronta vira restrição para a próxima."
          opcoes={[
            { valor: "SelecionarTudoAntes", rotulo: "Selecionar tudo antes", detalhe: "Clica todas as paredes (ficam azuis), escolhe a fiada e o plugin processa na ordem dos cliques." },
            { valor: "ProcessarACadaClique", rotulo: "Processar a cada clique", detalhe: "Escolhe a fiada primeiro; cada parede clicada é processada na hora. Esc termina." },
          ]}
        />
        <CampoNumerico
          caminho={["Edicao", "PausaNaEdicaoDeNosSegundos"]}
          rotulo="Pausa na edição de nós"
          ajuda="O comando Edição de nós aproxima a vista de cada nó e espera este tempo antes e depois de inverter a amarração, para dar tempo de ver a troca. 0 = sem pausa."
        />
      </Grupo>
    </>
  );
}
