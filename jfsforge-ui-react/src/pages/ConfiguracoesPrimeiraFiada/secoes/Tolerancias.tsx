import { CabecalhoDeSecao, Grupo } from "../../../ui";
import { CampoNumerico } from "../camposLigados";
import { AvisoAvancado } from "./comum";

export function SecaoTolerancias() {
  return (
    <>
      <CabecalhoDeSecao titulo="Tolerâncias" descricao="Precisão com que o plugin lê o desenho. Aumente só se o desenho tiver imprecisões e o plugin reclamar." />
      <AvisoAvancado />
      <Grupo>
        <CampoNumerico caminho={["Tolerancias", "ParalelismoGraus"]} rotulo="Paralelismo" />
        <CampoNumerico caminho={["Tolerancias", "AgrupamentoDeNosCm"]} rotulo="Agrupamento de encontros" />
        <CampoNumerico caminho={["Tolerancias", "PontaQuaseEncostadaCm"]} rotulo="Ponta quase encostada" />
        <CampoNumerico caminho={["Tolerancias", "MargemDeVizinhasCm"]} rotulo="Margem das vizinhas" />
        <CampoNumerico caminho={["Tolerancias", "EspessuraDoNucleoCm"]} rotulo="Espessura do núcleo" />
        <CampoNumerico caminho={["Tolerancias", "FechamentoCm"]} rotulo="Fechamento" />
      </Grupo>
    </>
  );
}
