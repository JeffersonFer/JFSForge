import { Aviso, CabecalhoDeSecao, Grupo } from "../../../ui";
import { CampoLigado, InterruptorLigado } from "../camposLigados";

export function SecaoAberturas() {
  return (
    <>
      <CabecalhoDeSecao
        titulo="Portas e janelas"
        descricao="A modulação passa contínua por cima dos vãos e o compatibilizador recorta depois; as fiadas já são escolhidas pensando no recorte."
      />
      <Aviso tom="informacao" titulo="No batente, por fora, sempre um bloco bom">
        Um 39 ou 34 inteiro faceando o batente, ou um bloco atravessando de modo que o compatibilizador deixe 19, 34 ou 39
        (54 muito raro; 19, 4 e 9 inteiros nunca). Os custos ficam na tabela de peças (Avançado), colunas “Faceando batente”,
        “Sobra no batente” e “No vão”.
      </Aviso>
      <Grupo>
        <CampoLigado
          caminho={["Aberturas", "CompensadoresSobJanelas"]}
          rotulo="Compensadores para baixo das janelas"
          ajuda="Além das portas, puxar compensadores também para baixo das janelas: nas fiadas que repetem a 1ª e a 2ª até a altura da janela, eles somem no recorte. Embaixo da janela continuam visíveis."
        >
          <InterruptorLigado caminho={["Aberturas", "CompensadoresSobJanelas"]} rotuloAcessivel="Compensadores para baixo das janelas" />
        </CampoLigado>
      </Grupo>
    </>
  );
}
