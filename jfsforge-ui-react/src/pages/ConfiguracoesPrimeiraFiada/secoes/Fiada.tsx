import { CabecalhoDeSecao, Grupo } from "../../../ui";
import { CampoNumerico } from "../camposLigados";

export function SecaoFiada() {
  return (
    <>
      <CabecalhoDeSecao titulo="Fiada" descricao="Medidas verticais usadas pelos comandos de fiada." />
      <Grupo>
        <CampoNumerico caminho={["AlturaDaFiadaCm"]} rotulo="Altura da fiada" ajuda="Bloco + junta horizontal. A 2ª fiada é lançada esta altura acima da base da parede." />
      </Grupo>
    </>
  );
}
