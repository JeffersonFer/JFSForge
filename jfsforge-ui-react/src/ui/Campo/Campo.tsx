import type { ReactNode } from "react";
import { Explicacao } from "../Explicacao/Explicacao";
import styles from "./Campo.module.css";

type Props = {
  rotulo: string;
  /** Explicação curta embaixo do rótulo. */
  ajuda?: ReactNode;
  /** Explicação longa, num balão aberto pelo ícone "?" ao lado do rótulo (deixa a tela limpa). */
  explicacao?: ReactNode;
  /** Texto pequeno embaixo do controle (ex.: faixa válida). Some quando há erro. */
  dica?: ReactNode;
  erro?: string;
  /** Mostra a marca de "diferente do padrão". */
  alterado?: boolean;
  /** Linha esmaecida (ex.: regra desligada). */
  apagado?: boolean;
  /** id do controle, para o rótulo apontar para ele. */
  idDoControle?: string;
  /** Ação ao lado do controle (ex.: voltar à fábrica). */
  acao?: ReactNode;
  children: ReactNode;
};

/** Linha de formulário: rótulo e explicação à esquerda, controle à direita. Use dentro de um Grupo. */
export function Campo(props: Props) {
  return (
    <div className={`${styles.campo} ${props.erro ? styles.comErro : ""} ${props.apagado ? styles.apagado : ""}`}>
      <div className={styles.texto}>
        <div className={styles.linhaDoRotulo}>
          <label className={styles.rotulo} htmlFor={props.idDoControle}>
            {props.rotulo}
            {props.alterado && <span className={styles.marcaAlterado} title="Diferente do padrão de fábrica" />}
          </label>
          {props.explicacao && <Explicacao titulo={props.rotulo}>{props.explicacao}</Explicacao>}
        </div>
        {props.ajuda && <p className={styles.ajuda}>{props.ajuda}</p>}
      </div>
      <div className={styles.controle}>
        <div className={styles.linhaDoControle}>
          {props.children}
          {props.acao}
        </div>
        {props.erro ? <p className={styles.erro} role="alert">{props.erro}</p> : props.dica && <p className={styles.dica}>{props.dica}</p>}
      </div>
    </div>
  );
}
