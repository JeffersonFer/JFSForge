import { Aviso, Botao } from "../../ui";
import { agruparPorAltura } from "./casos";
import type { Pendencias } from "./estadoSalvo";
import { contar, formatar, juntar } from "./textos";
import styles from "./ArmadorDeParedes.module.css";

/**
 * Ao reabrir a janela: paredes que mudaram de altura/posição (não combinam mais com o caso) e paredes novas no
 * modelo. "Atualizar casos" leva cada uma para o caso da altura dela (ou cria o caso).
 */
export function AvisoDoModelo(props: { pendencias: Pendencias; desligado: boolean; atualizar: () => void; ignorar: () => void }) {
  const { deslocadas, novas } = props.pendencias;
  const alturasNovas = agruparPorAltura(novas).map((grupo) => `${formatar(grupo.alturaCm)} cm`);
  const partes = [
    novas.length > 0 ? `${contar(novas.length, "parede nova", "paredes novas")} no modelo (${juntar(alturasNovas)})` : "",
    deslocadas.length > 0 ? `${contar(deslocadas.length, "parede")} mudou de altura ou de posição` : "",
  ].filter(Boolean);

  return (
    <Aviso tom="atencao" titulo="O modelo mudou desde a última vez">
      <p className={styles.paragrafo}>{juntar(partes)}. “Atualizar casos” põe cada uma no caso da altura dela (ou cria o caso); o que já foi configurado nos casos fica.</p>
      <div className={styles.acoesDoAviso}>
        <Botao variante="secundario" disabled={props.desligado} onClick={props.atualizar}>Atualizar casos</Botao>
        <Botao variante="texto" disabled={props.desligado} onClick={props.ignorar}>Ignorar</Botao>
      </div>
    </Aviso>
  );
}
